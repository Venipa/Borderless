using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Borderless.App.Helpers;
using Borderless.App.Models;
using Borderless.App.Native;
using Microsoft.Win32.SafeHandles;

namespace Borderless.App.Services;

/// <summary>
/// Lowers or mutes a process's Core Audio sessions while it is in the background, then restores them, with an optional fade.
/// Each level is set once per switch; mixer changes after that are left alone (and learned while lowered).
/// The same for the apps of "Lower other apps", by executable name, while a game that asks for it is in front.
/// All COM work runs on one MTA thread that also steps the fades. Windows reports new sessions, mixer changes and
/// default device switches through hand-written COM sinks (NativeAOT has no built-in COM interop), so nothing is polled.
/// </summary>
public sealed unsafe class AudioMuteService : IDisposable
{
    /// <summary>A mixer level further than this from what Borderless set was changed by the user.</summary>
    internal const float LearnThreshold = 0.005f;

    /// <summary>-60 dB: stands in for 0 on the curve, which has no decibel value.</summary>
    internal const float SilenceFloor = 0.001f;

    private const int StepMs = 16;

    /// <summary>Passed with every level and mute Borderless sets, so its own changes come back recognisable.</summary>
    internal static readonly Guid OwnContext = new("6F0B2B7C-3C1E-4C55-9E57-6D1B8A0F4A21");

    private readonly Dictionary<int, ProcessAudio> _processes = new();
    // Last target asked for per process, so the engine's repeats of it are dropped before they reach the audio thread.
    private readonly Dictionary<int, AudioTarget> _requested = new();
    private LowerApps? _requestedApps;
    private readonly LoweredAudioStore? _store;
    private readonly object _gate = new();
    private readonly Queue<Action> _work = new();
    private readonly AutoResetEvent _wake = new(false);
    private readonly Thread _thread;
    private FadeTimes? _fade;
    private bool _stopping;
    private bool _disposed;

    // Audio thread only.
    private IntPtr _enumerator, _device, _manager, _sessionSink, _deviceSink;
    private LowerApps? _apps;

    public AudioMuteService(LoweredAudioStore? store = null)
    {
        _store = store;
        _thread = new Thread(Run) { IsBackground = true, Name = "Borderless audio" };
        _thread.SetApartmentState(ApartmentState.MTA);
        _thread.Start();
    }

    /// <summary>Raised on the UI thread (process id, percent 5-100) when the user changed a lowered game's level in the mixer.</summary>
    public event Action<int, int>? BackgroundVolumeLearned;

    /// <summary>Fade durations; null = levels change at once.</summary>
    public FadeTimes? Fade
    {
        get { lock (_gate) return _fade; }
        set { lock (_gate) _fade = value; }
    }

    /// <param name="background">null = in front, 0 = mute, 1-100 = lowered to percent.</param>
    /// <param name="front">Level while in front; null = put back the level read before lowering.</param>
    public void SetVolume(int processId, int? background, int? front)
    {
        var target = new AudioTarget(background, background is null ? front : null);
        lock (_gate)
        {
            if (_requested.TryGetValue(processId, out var last) && last == target)
            {
                return;
            }

            _requested[processId] = target;
        }

        Post(() => Retarget(processId, target));
    }

    /// <summary>Puts the level read before lowering back and forgets the process (rule off, deleted, process gone).</summary>
    public void Clear(int processId)
    {
        lock (_gate)
        {
            _requested.Remove(processId);
        }

        Post(() => ClearNow(processId));
    }

    /// <summary>Lowers the sessions of these apps, also ones that open later; null = fade them back.</summary>
    internal void LowerOtherApps(LowerApps? apps)
    {
        lock (_gate)
        {
            if (LowerApps.Same(_requestedApps, apps))
            {
                return;
            }

            _requestedApps = apps;
        }

        Post(() => ApplyApps(apps));
    }

    /// <summary>Startup: puts back apps a previous run left lowered, now or when they open a session again.</summary>
    public void RestoreApps() => Post(() => ApplyApps(_apps));

    /// <summary>Paths of the apps that have an audio session now.</summary>
    public Task<IReadOnlyList<string>> ReadAppPathsAsync()
    {
        var result = new TaskCompletionSource<IReadOnlyList<string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        Post(() =>
        {
            var apps = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                EnumerateSessions(control =>
                {
                    if (ProcessIdOf(control) is { } pid && NativeMethods.TryGetProcessPath(pid) is { } app)
                    {
                        apps.Add(app);
                    }
                });
            }
            finally
            {
                result.SetResult([.. apps]);
            }
        });
        return result.Task;
    }

    /// <summary>The level the game plays at in front: the one read before lowering while lowered, else its mixer level now.</summary>
    public float? ReadFrontLevel(int processId)
    {
        lock (_gate)
        {
            if (_processes.TryGetValue(processId, out var state))
            {
                if (state.Target.Background is not null)
                {
                    return state.Original;
                }

                return state.Sessions.Values.Select(s => (float?)(s.InFade ? s.To : s.Level)).FirstOrDefault();
            }
        }

        // Not tracked (rule without game volume, or not matched yet): one walk, only while the editor asks.
        var result = new StrongBox<float?>();
        var done = new ManualResetEventSlim();
        Post(() =>
        {
            try
            {
                Walk(processId, volume =>
                {
                    result.Value ??= TryGetLevel(volume);
                });
            }
            finally
            {
                done.Set();
            }
        });
        done.Wait(250);
        return result.Value;
    }

    /// <summary>Startup: puts back a level a previous run left lowered.</summary>
    public void RestoreLevel(int processId, float level) => Post(() =>
    {
        Walk(processId, volume =>
        {
            SetLevel(volume, level);
            SetMute(volume, false);
        });
        _store?.Remove(processId);
    });

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        lock (_work)
        {
            _work.Enqueue(Shutdown);
            _stopping = true;
        }

        _wake.Set();
        _thread.Join(TimeSpan.FromSeconds(3));
    }

    /// <summary>Equal decibel steps: from * (to / from)^t, with 0 taken as the silence floor.</summary>
    internal static float FadeLevel(float from, float to, double t)
    {
        var a = Math.Max(from, SilenceFloor);
        var b = Math.Max(to, SilenceFloor);
        return (float)(a * Math.Pow(b / a, Math.Clamp(t, 0, 1)));
    }

    internal static FadeTimes FadeDurations(FadeSpeed speed) => speed switch
    {
        FadeSpeed.Short => new FadeTimes(150, 300),
        FadeSpeed.Long => new FadeTimes(400, 1000),
        _ => new FadeTimes(250, 600),
    };

    /// <summary>Going to the background is quicker than coming back; 0 = no fade.</summary>
    internal static int FadeMs(FadeTimes? times, bool toBackground) =>
        times is { } t ? (toBackground ? t.ToBackgroundMs : t.ToFrontMs) : 0;

    /// <summary>Never raises a session above the level it had: 30% on an app already at 20% leaves it at 20%.</summary>
    internal static float LoweredLevel(float original, int percent) => Math.Min(original, percent / 100f);

    /// <summary>In front: the rule's level when set, else the level read before lowering (null = leave the level).</summary>
    internal static float? FrontLevel(int? frontPercent, float? original) =>
        frontPercent is { } percent ? Math.Clamp(percent, 5, 100) / 100f : original;

    /// <summary>Only a lowered (not muted) session Borderless already set, moved away from what it set, is learned.</summary>
    internal static bool ShouldLearn(AudioTarget target, bool knownSession, float set, float current) =>
        knownSession && target.Background is > 0 && Math.Abs(current - set) > LearnThreshold;

    internal static int LearnedPercent(float level) => Math.Clamp((int)Math.Round(level * 100f), 5, 100);

    /// <summary>What a session level change means: Borderless's own (fade steps included), a mixer change to keep, or one to learn.</summary>
    internal static MixerChange OnMixerChange(Guid context, AudioTarget target, float set, float current) =>
        context == OwnContext ? MixerChange.Ignore
        : ShouldLearn(target, true, set, current) ? MixerChange.Learn
        : MixerChange.Adopt;

    /// <summary>The level an app had before it was lowered; a session that starts at the level it was lowered to was closed meanwhile.</summary>
    internal static float LevelBefore(LoweredAudioEntry? lowered, float current) =>
        lowered is not null && Math.Abs(current - lowered.SetLevel) <= LearnThreshold ? lowered.Level : current;

    /// <summary>What to keep for a game that went away while lowered: Windows starts it at that level next time. Null when it was not lowered.</summary>
    internal static LoweredAudioEntry? ClosedWhileLowered(string? name, AudioTarget target, float? original) =>
        name is not null && original is { } level && target.Background is > 0 and { } percent && LoweredLevel(level, percent) is var set && set < level
            ? new LoweredAudioEntry { App = name, Level = level, SetLevel = set }
            : null;

    internal enum MixerChange
    {
        Ignore,
        Adopt,
        Learn,
    }

    internal readonly record struct AudioTarget(int? Background, int? Front);

    private void Post(Action action)
    {
        lock (_work)
        {
            if (_stopping)
            {
                return;
            }

            _work.Enqueue(action);
        }

        _wake.Set();
    }

    private void Run()
    {
        var initHr = CoInitializeEx(IntPtr.Zero, CoInitMultithreaded);
        var timer = CreateWaitableTimerExW(IntPtr.Zero, IntPtr.Zero, CreateWaitableTimerHighResolution, TimerAllAccess);
        using var timerWait = timer != 0 ? new NativeWait(timer) : null;
        WaitHandle[] waits = timerWait is null ? [_wake] : [_wake, timerWait];
        while (true)
        {
            Action? next;
            bool stop;
            lock (_work)
            {
                _work.TryDequeue(out next);
                stop = _stopping;
            }

            if (next is not null)
            {
                try
                {
                    next();
                }
                catch
                {
                    // Audio sessions come and go; ignore transient COM failures.
                }

                continue;
            }

            if (stop)
            {
                break;
            }

            if (!StepFades())
            {
                _wake.WaitOne();
            }
            else if (timerWait is null)
            {
                _wake.WaitOne(StepMs);
            }
            else
            {
                // Default timer resolution is ~15.6 ms, too coarse for ~60 steps/s.
                var due = -StepMs * 10_000L;
                SetWaitableTimer(timer, &due, 0, IntPtr.Zero, IntPtr.Zero, 0);
                WaitHandle.WaitAny(waits);
            }
        }

        if (initHr >= 0)
        {
            CoUninitialize();
        }
    }

    private void Retarget(int processId, AudioTarget target)
    {
        lock (_gate)
        {
            var known = _processes.TryGetValue(processId, out var state);
            if (state?.App is { } app)
            {
                // Its own rule takes over, and reads the level it had.
                PutBackApp(state);
                state.App = null;
                _store?.RemoveApp(app);
            }

            if (known && state!.Target == target)
            {
                return;
            }

            if (state is null)
            {
                state = new ProcessAudio(processId) { Name = NativeMethods.TryGetProcessFileName(processId) };
                _processes[processId] = state;
            }

            // Read fresh at every lowering; changing the level while already lowered keeps the first read.
            if (target.Background is not null && state.Target.Background is null)
            {
                state.Original = null;
            }

            state.Target = target;
            if (!known)
            {
                AttachSessions(state);
            }

            Start(state, state.Sessions.Values, instant: false);
            UpdateStore(state);
        }
    }

    /// <summary>Starts each session toward the target from where it is now, so a switch mid-fade turns around without a jump.</summary>
    private void Start(ProcessAudio state, IEnumerable<Session> sessions, bool instant)
    {
        var target = state.Target;
        if (target.Background is not null)
        {
            // Mid-fade toward front, the level it was heading to is the one it plays at in front.
            state.Original ??= state.Sessions.Values.Select(s => (float?)(s.InFade ? s.To : s.Level)).FirstOrDefault();
        }
        float? goal = target.Background switch
        {
            null => FrontLevel(target.Front, state.Original),
            0 => SilenceFloor,
            { } percent => LoweredLevel(state.Original ?? 1f, percent),
        };
        var mute = target.Background == 0;
        var ms = instant ? 0 : FadeMs(_fade, toBackground: target.Background is not null);
        foreach (var s in sessions)
        {
            var to = goal ?? s.Level;
            if (s.Muted && !mute)
            {
                // Unmute at the floor, then fade up: the level under the mute can be anything.
                if (ms > 0 && SetLevel(s.Volume, SilenceFloor))
                {
                    s.Level = SilenceFloor;
                }

                if (SetMute(s.Volume, false))
                {
                    s.Muted = false;
                }
            }

            Begin(s, to, mute, ms);
        }
    }

    private void Begin(Session s, float to, bool mute, int ms)
    {
        s.From = s.Level;
        s.To = to;
        s.MuteAtEnd = mute;
        s.Start = Stopwatch.GetTimestamp();
        s.Ms = ms;
        s.InFade = ms > 0 && !s.Muted && (mute || Math.Abs(s.From - s.To) > 0.0001f);
        if (!s.InFade)
        {
            Finish(s.Owner, s);
        }
    }

    private int? LowerTo(string app) => _apps?.Names.Contains(app) == true ? _apps.Percent : null;

    private void ApplyApps(LowerApps? apps)
    {
        lock (_gate)
        {
            _apps = apps;
            foreach (var state in _processes.Values.Where(p => p.App is not null))
            {
                foreach (var s in state.Sessions.Values)
                {
                    FadeApp(s, state.App!, instant: false);
                }
            }

            if (apps is not null || _store?.HasApps == true)
            {
                EnumerateSessions(control => TakeApp(control, instant: false));
            }

            ForgetRestoredApps();
        }
    }

    /// <summary>Keeps a session of an app that is lowered now, or of one that closed while it was lowered.</summary>
    private void TakeApp(IntPtr control, bool instant)
    {
        if (ProcessIdOf(control) is not { } pid)
        {
            return;
        }

        if (!_processes.TryGetValue(pid, out var state))
        {
            if (NativeMethods.TryGetProcessFileName(pid) is not { } name || (LowerTo(name) is null && _store?.FindApp(name) is null))
            {
                return;
            }

            state = new ProcessAudio(pid) { App = name, Name = name };
        }

        // Without App it is handled by its own rule.
        if (state.App is { } app && Attach(state, control) is { } session)
        {
            _processes[pid] = state;
            FadeApp(session, app, instant);
        }
    }

    /// <summary>Toward the lowered level, or back; a muted app stays muted.</summary>
    private void FadeApp(Session s, string app, bool instant)
    {
        var current = s.InFade ? s.To : s.Level;
        var percent = LowerTo(app);
        float to;
        if (percent is { } p)
        {
            if (s.KeepLevel)
            {
                return;
            }

            s.Original ??= LevelBefore(_store?.FindApp(app), current);
            to = LoweredLevel(s.Original.Value, p);
            if (to < s.Original)
            {
                _store?.SetApp(app, s.Original.Value, to);
            }
        }
        else
        {
            to = s.KeepLevel ? current : s.Original ?? LevelBefore(_store?.FindApp(app), current);
            s.Original = null;
            s.KeepLevel = false;
        }

        Begin(s, to, mute: false, instant ? 0 : FadeMs(_fade, toBackground: percent is not null));
    }

    /// <summary>An app without a session now stays in the file until it opens one.</summary>
    private void ForgetRestoredApps()
    {
        foreach (var state in _processes.Values)
        {
            if (state.App is { } app && state.Sessions.Count > 0 && LowerTo(app) is null)
            {
                _store?.RemoveApp(app);
            }
        }
    }

    private static void PutBackApp(ProcessAudio state)
    {
        foreach (var s in state.Sessions.Values)
        {
            var level = s.Original ?? (s.InFade ? s.To : s.Level);
            s.InFade = false;
            s.Original = null;
            s.KeepLevel = false;
            if (level != s.Level && SetLevel(s.Volume, level))
            {
                s.Level = level;
            }
        }
    }

    private void Finish(ProcessAudio state, Session s)
    {
        s.InFade = false;
        if (s.MuteAtEnd)
        {
            if (SetMute(s.Volume, true))
            {
                s.Muted = true;
            }

            // Back to the level under the mute, so unmuting in the mixer is audible again.
            s.To = state.Original ?? s.From;
        }

        if (Math.Abs(s.To - s.Level) > 0.000001f && SetLevel(s.Volume, s.To))
        {
            s.Level = s.To;
        }
    }

    /// <summary>One step of every running fade, by elapsed time so a late step catches up; false when none runs.</summary>
    private bool StepFades()
    {
        lock (_gate)
        {
            var now = Stopwatch.GetTimestamp();
            var any = false;
            foreach (var state in _processes.Values)
            {
                foreach (var s in state.Sessions.Values)
                {
                    if (!s.InFade)
                    {
                        continue;
                    }

                    var t = Stopwatch.GetElapsedTime(s.Start, now).TotalMilliseconds / s.Ms;
                    if (t >= 1)
                    {
                        Finish(state, s);
                        continue;
                    }

                    var level = FadeLevel(s.From, s.To, t);
                    if (SetLevel(s.Volume, level))
                    {
                        s.Level = level;
                    }

                    any = true;
                }
            }

            return any;
        }
    }

    private void UpdateStore(ProcessAudio state)
    {
        if (state.Target.Background is { } bg && state.Original is { } original)
        {
            _store?.Set(state.ProcessId, original, bg == 0, state.Name, LoweredLevel(original, bg));
        }
        else if (state.Target.Background is null)
        {
            _store?.Remove(state.ProcessId);
        }
    }

    private void ClearNow(int processId)
    {
        List<Session> gone;
        lock (_gate)
        {
            if (!_processes.Remove(processId, out var state))
            {
                Walk(processId, volume => SetMute(volume, false));
                _store?.Remove(processId);
                return;
            }

            gone = [.. state.Sessions.Values];
            state.Sessions.Clear();
            RestoreSessions(state, gone);
        }

        Detach(gone);
    }

    /// <summary>Puts the level read before lowering back at once (exit and rule off never wait for a fade).</summary>
    private void RestoreSessions(ProcessAudio state, List<Session> sessions)
    {
        if (sessions.Count == 0 || NativeMethods.TryGetProcessFileName(state.ProcessId) is null)
        {
            Remember(state);
        }

        foreach (var s in sessions)
        {
            s.Attached = false;
            if (state.Original is { } level)
            {
                SetLevel(s.Volume, level);
            }

            SetMute(s.Volume, false);
        }

        _store?.Remove(state.ProcessId);
    }

    /// <summary>Nothing left to put the level back on: keep it by name until a session starts at the lowered level.</summary>
    private void Remember(ProcessAudio state)
    {
        if (ClosedWhileLowered(state.Name, state.Target, state.Original) is { } entry)
        {
            _store?.SetApp(entry.App!, entry.Level, entry.SetLevel);
        }
    }

    /// <summary>Default output changed: the old device keeps its own level for the game, and the new one is read fresh.</summary>
    private void LeaveDevice(ProcessAudio state)
    {
        var putBack = state.Sessions.Count > 0;
        foreach (var s in state.Sessions.Values)
        {
            var level = state.Target.Background is null ? (s.InFade ? s.To : s.Level) : state.Original ?? s.Level;
            s.InFade = false;
            putBack &= level == s.Level || SetLevel(s.Volume, level);
            if (state.Target.Background == 0)
            {
                SetMute(s.Volume, false);
            }
        }

        if (!putBack)
        {
            // The device is unplugged.
            Remember(state);
        }

        state.Original = null;
        state.Lowered = null;
        _store?.Remove(state.ProcessId);
    }

    private void Shutdown()
    {
        List<Session> gone = [];
        lock (_gate)
        {
            foreach (var state in _processes.Values)
            {
                var sessions = state.Sessions.Values.ToList();
                gone.AddRange(sessions);
                if (state.App is { } app)
                {
                    PutBackApp(state);
                    sessions.ForEach(s => s.Attached = false);
                    _store?.RemoveApp(app);
                    continue;
                }

                state.Sessions.Clear();
                RestoreSessions(state, sessions);
            }

            _processes.Clear();
        }

        Detach(gone);
        CloseDevice();
        if (_enumerator != 0 && _deviceSink != 0)
        {
            // IMMDeviceEnumerator::UnregisterEndpointNotificationCallback (slot 7)
            _ = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Slot(_enumerator, 7))(_enumerator, _deviceSink);
        }

        Release(ref _deviceSink);
        Release(ref _sessionSink);
        Release(ref _enumerator);
    }

    /// <summary>Default output changed: sessions on the old device are gone, so take the new device's and give them the current levels.</summary>
    private void Rebuild()
    {
        List<Session> gone = [];
        lock (_gate)
        {
            foreach (var state in _processes.Values.ToList())
            {
                if (state.App is { } app)
                {
                    // Windows keeps levels per device: don't leave the old one lowered.
                    PutBackApp(state);
                    _store?.RemoveApp(app);
                    _processes.Remove(state.ProcessId);
                }
                else
                {
                    LeaveDevice(state);
                }

                foreach (var s in state.Sessions.Values)
                {
                    s.Attached = false;
                    gone.Add(s);
                }

                state.Sessions.Clear();
            }
        }

        Detach(gone);
        CloseDevice();
        lock (_gate)
        {
            foreach (var state in _processes.Values)
            {
                Start(state, AttachSessions(state), instant: true);
                UpdateStore(state);
            }
        }

        ApplyApps(_apps);
    }

    private void OnSessionCreated(IntPtr control)
    {
        try
        {
            lock (_gate)
            {
                // The current level at once; a fade is for the switch, not for a sound that starts later.
                if (ProcessIdOf(control) is { } pid && _processes.TryGetValue(pid, out var state) && state.App is null)
                {
                    if (Attach(state, control) is { } session)
                    {
                        Start(state, [session], instant: true);
                        UpdateStore(state);
                    }
                }
                else
                {
                    TakeApp(control, instant: true);
                    ForgetRestoredApps();
                }
            }
        }
        finally
        {
            Release(control);
        }
    }

    private void Drop(Session session)
    {
        lock (_gate)
        {
            if (!session.Attached)
            {
                return;
            }

            session.Attached = false;
            session.Owner.Sessions.Remove(session.Id);
            if (session.Owner is { App: not null, Sessions.Count: 0 } app)
            {
                _processes.Remove(app.ProcessId);
            }
        }

        Detach([session]);
    }

    private void OnVolumeChanged(Session s, float level, bool muted, Guid context)
    {
        lock (_gate)
        {
            if (!s.Attached)
            {
                return;
            }

            var state = s.Owner;
            var change = OnMixerChange(context, state.Target, s.Level, level);
            if (change == MixerChange.Ignore)
            {
                return;
            }

            if (state.App is { } app)
            {
                if (Math.Abs(level - s.Level) <= LearnThreshold)
                {
                    s.Muted = muted;
                    return;
                }

                // The user's level now: nothing is put back over it.
                s.KeepLevel = LowerTo(app) is not null;
                s.Original = null;
            }

            var wasFading = s.InFade;
            s.InFade = false;
            s.Level = level;
            s.Muted = muted;
            if (wasFading)
            {
                // A fade step may have landed after the user's change and before this event: put the user's level back.
                Post(() =>
                {
                    lock (_gate)
                    {
                        if (s.Attached && !s.InFade)
                        {
                            SetLevel(s.Volume, s.Level);
                        }
                    }
                });
            }

            if (change != MixerChange.Learn)
            {
                return;
            }

            // The rule gets this value back from the engine: equal target, so nothing is re-applied.
            state.Target = state.Target with { Background = LearnedPercent(level) };
            _requested[state.ProcessId] = state.Target;
            if (state.LearnPending)
            {
                return;
            }

            // One UI post per burst: a mixer drag fires many events.
            state.LearnPending = true;
            UiDispatch.Post(() =>
            {
                int percent;
                lock (_gate)
                {
                    state.LearnPending = false;
                    if (state.Target.Background is not { } p || p == 0)
                    {
                        return;
                    }

                    percent = p;
                }

                BackgroundVolumeLearned?.Invoke(state.ProcessId, percent);
            });
        }
    }

    // ---- Device and sessions (audio thread) ----

    /// <summary>Opens the default render device's session manager once and subscribes to new sessions and device switches.</summary>
    private bool EnsureDevice()
    {
        if (_manager != 0)
        {
            return true;
        }

        if (_enumerator == 0)
        {
            var clsid = MmDeviceEnumeratorClsid;
            var iid = MmDeviceEnumeratorIid;
            IntPtr enumerator = 0;
            if (CoCreateInstance(&clsid, IntPtr.Zero, ClsCtxInProcServer, &iid, &enumerator) != 0 || enumerator == 0)
            {
                return false;
            }

            _enumerator = enumerator;
            _deviceSink = NewSink(DeviceVtbl, MmNotificationClientIid, this);
            // IMMDeviceEnumerator::RegisterEndpointNotificationCallback (slot 6)
            _ = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Slot(_enumerator, 6))(_enumerator, _deviceSink);
        }

        IntPtr device = 0, manager = 0, sessions = 0;
        // IMMDeviceEnumerator::GetDefaultAudioEndpoint (slot 4)
        if (((delegate* unmanaged[Stdcall]<IntPtr, int, int, IntPtr*, int>)Slot(_enumerator, 4))(_enumerator, EDataFlowRender, ERoleMultimedia, &device) != 0 || device == 0)
        {
            return false;
        }

        // IMMDevice::Activate (slot 3)
        var managerIid = AudioSessionManager2Iid;
        if (((delegate* unmanaged[Stdcall]<IntPtr, Guid*, uint, IntPtr, IntPtr*, int>)Slot(device, 3))(device, &managerIid, ClsCtxInProcServer, IntPtr.Zero, &manager) != 0 || manager == 0)
        {
            Release(device);
            return false;
        }

        // IAudioSessionManager2::GetSessionEnumerator (slot 5): new-session notifications only start after one call.
        if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(manager, 5))(manager, &sessions) == 0)
        {
            Release(sessions);
        }

        _sessionSink = _sessionSink != 0 ? _sessionSink : NewSink(SessionNotificationVtbl, AudioSessionNotificationIid, this);
        // IAudioSessionManager2::RegisterSessionNotification (slot 6)
        _ = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Slot(manager, 6))(manager, _sessionSink);
        _device = device;
        _manager = manager;
        return true;
    }

    /// <summary>Lets go of the device; called outside the lock because unregistering waits for running callbacks.</summary>
    private void CloseDevice()
    {
        if (_manager != 0 && _sessionSink != 0)
        {
            // IAudioSessionManager2::UnregisterSessionNotification (slot 7)
            _ = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Slot(_manager, 7))(_manager, _sessionSink);
        }

        Release(ref _manager);
        Release(ref _device);
    }

    /// <summary>Takes the process's current sessions on the device (once per newly tracked process or device).</summary>
    private List<Session> AttachSessions(ProcessAudio state)
    {
        List<Session> added = [];
        EnumerateSessions(control =>
        {
            if (ProcessIdOf(control) == state.ProcessId && Attach(state, control) is { } session)
            {
                added.Add(session);
            }
        });
        return added;
    }

    private void Walk(int processId, Action<IntPtr> visit) => EnumerateSessions(control =>
    {
        IntPtr volume = 0;
        var volumeIid = SimpleAudioVolumeIid;
        if (ProcessIdOf(control) == processId && Marshal.QueryInterface(control, in volumeIid, out volume) == 0)
        {
            visit(volume);
        }

        Release(volume);
    });

    /// <summary>Visits each session control of the default device; the control is released after the visit.</summary>
    private void EnumerateSessions(Action<IntPtr> visit)
    {
        IntPtr sessions = 0;
        if (!EnsureDevice()
            || ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(_manager, 5))(_manager, &sessions) != 0
            || sessions == 0)
        {
            return;
        }

        try
        {
            // IAudioSessionEnumerator::GetCount (3), GetSession (4)
            var count = 0;
            _ = ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Slot(sessions, 3))(sessions, &count);
            var getSession = (delegate* unmanaged[Stdcall]<IntPtr, int, IntPtr*, int>)Slot(sessions, 4);
            for (var i = 0; i < count; i++)
            {
                IntPtr control = 0;
                if (getSession(sessions, i, &control) != 0 || control == 0)
                {
                    continue;
                }

                try
                {
                    visit(control);
                }
                finally
                {
                    Release(control);
                }
            }
        }
        finally
        {
            Release(sessions);
        }
    }

    /// <summary>Keeps the session (AddRef'd) and subscribes to its changes; null when it is already kept or not usable.</summary>
    private Session? Attach(ProcessAudio state, IntPtr control)
    {
        if (InstanceIdOf(control) is not { } id || state.Sessions.ContainsKey(id))
        {
            return null;
        }

        var volumeIid = SimpleAudioVolumeIid;
        if (Marshal.QueryInterface(control, in volumeIid, out var volume) != 0)
        {
            return null;
        }

        Marshal.AddRef(control);
        var session = new Session(this, state, id, control, volume);
        session.Level = TryGetLevel(volume) ?? 1f;
        if (state is { App: null, Name: { } name } && (state.Lowered ??= _store?.FindApp(name)) is { } lowered
            && LevelBefore(lowered, session.Level) is var before && before != session.Level && SetLevel(volume, before))
        {
            session.Level = before;
            _store?.RemoveApp(name);
        }

        int muted;
        session.Muted = ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Slot(volume, 6))(volume, &muted) == 0 && muted != 0;
        session.Sink = NewSink(SessionEventsVtbl, AudioSessionEventsIid, session);
        // IAudioSessionControl::RegisterAudioSessionNotification (slot 10)
        _ = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Slot(control, 10))(control, session.Sink);
        state.Sessions[id] = session;
        return session;
    }

    /// <summary>Unsubscribes and releases sessions; outside the lock because unregistering waits for running callbacks.</summary>
    private static void Detach(List<Session> sessions)
    {
        foreach (var s in sessions)
        {
            // IAudioSessionControl::UnregisterAudioSessionNotification (slot 11)
            _ = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Slot(s.Control, 11))(s.Control, s.Sink);
            Release(ref s.Sink);
            Release(ref s.Volume);
            Release(ref s.Control);
        }
    }

    private static int? ProcessIdOf(IntPtr control)
    {
        var iid = AudioSessionControl2Iid;
        if (Marshal.QueryInterface(control, in iid, out var control2) != 0)
        {
            return null;
        }

        try
        {
            // IAudioSessionControl2::GetProcessId (slot 14)
            uint pid = 0;
            return ((delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)Slot(control2, 14))(control2, &pid) == 0 ? (int)pid : null;
        }
        finally
        {
            Release(control2);
        }
    }

    private static string? InstanceIdOf(IntPtr control)
    {
        var iid = AudioSessionControl2Iid;
        if (Marshal.QueryInterface(control, in iid, out var control2) != 0)
        {
            return null;
        }

        try
        {
            // IAudioSessionControl2::GetSessionInstanceIdentifier (slot 13): unique per session, freed with CoTaskMemFree.
            IntPtr idPtr = 0;
            if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(control2, 13))(control2, &idPtr) != 0 || idPtr == 0)
            {
                return null;
            }

            var id = Marshal.PtrToStringUni(idPtr);
            Marshal.FreeCoTaskMem(idPtr);
            return id;
        }
        finally
        {
            Release(control2);
        }
    }

    // ISimpleAudioVolume: SetMasterVolume (3), GetMasterVolume (4), SetMute (5), GetMute (6)
    private static bool SetLevel(IntPtr volume, float level)
    {
        var context = OwnContext;
        return ((delegate* unmanaged[Stdcall]<IntPtr, float, Guid*, int>)Slot(volume, 3))(volume, level, &context) == 0;
    }

    private static float? TryGetLevel(IntPtr volume)
    {
        float level;
        return ((delegate* unmanaged[Stdcall]<IntPtr, float*, int>)Slot(volume, 4))(volume, &level) == 0 ? level : null;
    }

    private static bool SetMute(IntPtr volume, bool mute)
    {
        var context = OwnContext;
        return ((delegate* unmanaged[Stdcall]<IntPtr, int, Guid*, int>)Slot(volume, 5))(volume, mute ? 1 : 0, &context) == 0;
    }

    private static IntPtr Slot(IntPtr comObject, int index) => (*(IntPtr**)comObject)[index];

    private static void Release(IntPtr comObject)
    {
        if (comObject != 0)
        {
            Marshal.Release(comObject);
        }
    }

    private static void Release(ref IntPtr comObject)
    {
        Release(comObject);
        comObject = 0;
    }

    private sealed class ProcessAudio(int processId)
    {
        public readonly int ProcessId = processId;

        // Executable name, null when Windows does not tell.
        public string? Name;

        // Left over from a run that closed, or a device that was unplugged, while lowered.
        public LoweredAudioEntry? Lowered;

        // Executable name while it is handled as one of the other apps; null = by its own rule.
        public string? App;

        // default = in front, level left alone.
        public AudioTarget Target;

        // Mixer level read before lowering; kept while in front so late sessions get it too.
        public float? Original;

        public bool LearnPending;

        // Kept sessions by instance id.
        public readonly Dictionary<string, Session> Sessions = new(StringComparer.Ordinal);
    }

    private sealed class Session(AudioMuteService service, ProcessAudio owner, string id, IntPtr control, IntPtr volume)
    {
        public readonly AudioMuteService Service = service;
        public readonly ProcessAudio Owner = owner;
        public readonly string Id = id;
        public IntPtr Control = control;
        public IntPtr Volume = volume;
        public IntPtr Sink;
        public bool Attached = true;

        // Level the session has (set by Borderless or adopted from the mixer).
        public float Level;
        public bool Muted;

        // Other apps only: the level before lowering, and whether the user changed it since.
        public float? Original;
        public bool KeepLevel;

        public bool InFade;
        public bool MuteAtEnd;
        public float From;
        public float To;
        public long Start;
        public int Ms;
    }

    private sealed class NativeWait : WaitHandle
    {
        public NativeWait(IntPtr handle) => SafeWaitHandle = new SafeWaitHandle(handle, ownsHandle: true);
    }

    // ---- COM sinks: a native object whose first field is the vtable, the rest is ours ----

    [StructLayout(LayoutKind.Sequential)]
    private struct SinkObject
    {
        public IntPtr Vtbl;
        public int Refs;
        public IntPtr Target; // GCHandle to the managed side
        public Guid Iid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid FormatId;
        public uint PropertyId;
    }

    private static IntPtr NewSink(IntPtr vtbl, Guid iid, object target)
    {
        var sink = (SinkObject*)NativeMemory.Alloc((nuint)sizeof(SinkObject));
        sink->Vtbl = vtbl;
        sink->Refs = 1;
        sink->Target = GCHandle.ToIntPtr(GCHandle.Alloc(target));
        sink->Iid = iid;
        return (IntPtr)sink;
    }

    private static T? TargetOf<T>(IntPtr self) where T : class =>
        GCHandle.FromIntPtr(((SinkObject*)self)->Target).Target as T;

    private static IntPtr Vtable(ReadOnlySpan<IntPtr> slots)
    {
        var table = (IntPtr*)NativeMemory.Alloc((nuint)(slots.Length * sizeof(IntPtr)));
        slots.CopyTo(new Span<IntPtr>(table, slots.Length));
        return (IntPtr)table;
    }

    // IAudioSessionEvents (audiopolicy.h): OnDisplayNameChanged 3, OnIconPathChanged 4, OnSimpleVolumeChanged 5,
    // OnChannelVolumeChanged 6, OnGroupingParamChanged 7, OnStateChanged 8, OnSessionDisconnected 9.
    private static readonly IntPtr SessionEventsVtbl = Vtable(
    [
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)&SinkQueryInterface,
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, uint>)&SinkAddRef,
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, uint>)&SinkRelease,
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, int>)&IgnorePointers,
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, int>)&IgnorePointers,
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, float, int, Guid*, int>)&OnSimpleVolumeChanged,
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, uint, IntPtr, int>)&IgnoreChannelVolume,
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, int>)&IgnorePointers,
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, int, int>)&OnStateChanged,
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, int, int>)&OnSessionDisconnected,
    ]);

    // IAudioSessionNotification (audiopolicy.h): OnSessionCreated 3.
    private static readonly IntPtr SessionNotificationVtbl = Vtable(
    [
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)&SinkQueryInterface,
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, uint>)&SinkAddRef,
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, uint>)&SinkRelease,
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)&OnSessionCreatedCallback,
    ]);

    // IMMNotificationClient (mmdeviceapi.h): OnDeviceStateChanged 3, OnDeviceAdded 4, OnDeviceRemoved 5,
    // OnDefaultDeviceChanged 6, OnPropertyValueChanged 7.
    private static readonly IntPtr DeviceVtbl = Vtable(
    [
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)&SinkQueryInterface,
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, uint>)&SinkAddRef,
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, uint>)&SinkRelease,
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, int>)&IgnoreDeviceState,
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)&IgnoreDevice,
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)&IgnoreDevice,
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, int, int, IntPtr, int>)&OnDefaultDeviceChanged,
        (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr, PropertyKey, int>)&IgnoreProperty,
    ]);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int SinkQueryInterface(IntPtr self, Guid* iid, IntPtr* result)
    {
        var sink = (SinkObject*)self;
        if (*iid == IUnknownIid || *iid == sink->Iid)
        {
            Interlocked.Increment(ref sink->Refs);
            *result = self;
            return 0;
        }

        *result = 0;
        return ENoInterface;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint SinkAddRef(IntPtr self) => (uint)Interlocked.Increment(ref ((SinkObject*)self)->Refs);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint SinkRelease(IntPtr self)
    {
        var sink = (SinkObject*)self;
        var left = Interlocked.Decrement(ref sink->Refs);
        if (left == 0)
        {
            GCHandle.FromIntPtr(sink->Target).Free();
            NativeMemory.Free(sink);
        }

        return (uint)left;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int IgnorePointers(IntPtr self, IntPtr a, IntPtr b) => 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int IgnoreChannelVolume(IntPtr self, uint count, IntPtr volumes, uint changed, IntPtr context) => 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int IgnoreDeviceState(IntPtr self, IntPtr deviceId, uint state) => 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int IgnoreDevice(IntPtr self, IntPtr deviceId) => 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int IgnoreProperty(IntPtr self, IntPtr deviceId, PropertyKey key) => 0;

    // Callbacks run on Core Audio threads: no throwing, no Register/Unregister here, everything else posted.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int OnSimpleVolumeChanged(IntPtr self, float volume, int mute, Guid* context)
    {
        try
        {
            var ctx = context is null ? Guid.Empty : *context;
            if (ctx != OwnContext && TargetOf<Session>(self) is { } session)
            {
                session.Service.OnVolumeChanged(session, volume, mute != 0, ctx);
            }
        }
        catch
        {
            // Never let an exception cross into the audio service.
        }

        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int OnStateChanged(IntPtr self, int state)
    {
        if (state == AudioSessionStateExpired)
        {
            DropLater(self);
        }

        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int OnSessionDisconnected(IntPtr self, int reason)
    {
        DropLater(self);
        return 0;
    }

    private static void DropLater(IntPtr self)
    {
        try
        {
            if (TargetOf<Session>(self) is { } session)
            {
                session.Service.Post(() => session.Service.Drop(session));
            }
        }
        catch
        {
            // Never let an exception cross into the audio service.
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int OnSessionCreatedCallback(IntPtr self, IntPtr control)
    {
        try
        {
            if (control != 0 && TargetOf<AudioMuteService>(self) is { } service)
            {
                Marshal.AddRef(control);
                service.Post(() => service.OnSessionCreated(control));
            }
        }
        catch
        {
            // Never let an exception cross into the audio service.
        }

        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int OnDefaultDeviceChanged(IntPtr self, int flow, int role, IntPtr deviceId)
    {
        try
        {
            if (flow == EDataFlowRender && role == ERoleMultimedia && TargetOf<AudioMuteService>(self) is { } service)
            {
                service.Post(service.Rebuild);
            }
        }
        catch
        {
            // Never let an exception cross into the audio service.
        }

        return 0;
    }

    private const int EDataFlowRender = 0;
    private const int ERoleMultimedia = 1;
    private const int AudioSessionStateExpired = 2;
    private const int ENoInterface = unchecked((int)0x80004002);
    private const uint ClsCtxInProcServer = 0x1;
    private const uint CoInitMultithreaded = 0x0;
    private const uint CreateWaitableTimerHighResolution = 0x2;
    private const uint TimerAllAccess = 0x1F0003;

    private static readonly Guid IUnknownIid = new("00000000-0000-0000-C000-000000000046");
    private static readonly Guid MmDeviceEnumeratorClsid = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private static readonly Guid MmDeviceEnumeratorIid = new("A95664D2-9614-4F35-A746-DE8DB63617E6");
    private static readonly Guid MmNotificationClientIid = new("7991EEC9-7E89-4D85-8390-6C703CEC60C0");
    private static readonly Guid AudioSessionManager2Iid = new("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");
    private static readonly Guid AudioSessionNotificationIid = new("641DD20B-4D41-49CC-ABA3-174B9477BB08");
    private static readonly Guid AudioSessionEventsIid = new("24918ACC-64B3-37C1-8CA9-74A66E9957A8");
    private static readonly Guid AudioSessionControl2Iid = new("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D");
    private static readonly Guid SimpleAudioVolumeIid = new("87CE5498-68D6-44E5-9215-6DA47EF883D8");

    [DllImport("ole32.dll")]
    private static extern int CoCreateInstance(Guid* clsid, IntPtr outer, uint context, Guid* iid, IntPtr* instance);

    [DllImport("ole32.dll")]
    private static extern int CoInitializeEx(IntPtr reserved, uint coInit);

    [DllImport("ole32.dll")]
    private static extern void CoUninitialize();

    [DllImport("kernel32.dll")]
    private static extern IntPtr CreateWaitableTimerExW(IntPtr attributes, IntPtr name, uint flags, uint access);

    [DllImport("kernel32.dll")]
    private static extern int SetWaitableTimer(IntPtr timer, long* dueTime, int period, IntPtr completion, IntPtr arg, int resume);
}

/// <summary>Apps to lower while a game is in front, by executable name.</summary>
internal sealed record LowerApps(HashSet<string> Names, int Percent)
{
    /// <summary>The listed apps without the game itself and without apps whose own rule sets their volume; null when none is left.</summary>
    public static LowerApps? For(IEnumerable<string> listed, int percent, string? game, IEnumerable<string?> ownVolume)
    {
        var names = new HashSet<string>(listed, StringComparer.OrdinalIgnoreCase);
        foreach (var app in ownVolume.Append(game).OfType<string>())
        {
            names.Remove(app);
        }

        return names.Count > 0 ? new LowerApps(names, percent) : null;
    }

    public static bool Same(LowerApps? a, LowerApps? b) =>
        a is null || b is null ? ReferenceEquals(a, b) : a.Percent == b.Percent && a.Names.SetEquals(b.Names);
}

/// <summary>Fade durations in ms per direction.</summary>
public readonly record struct FadeTimes(int ToBackgroundMs, int ToFrontMs);
