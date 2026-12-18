using System.Runtime.InteropServices;

namespace Borderless.App.Services;

/// <summary>
/// Lowers or mutes a process's Core Audio sessions while it is in the background, then restores them.
/// Each level is set once per switch; mixer changes after that are left alone (and learned while lowered).
/// </summary>
public sealed class AudioMuteService : IDisposable
{
    private static readonly Guid AudioSessionManager2Iid = new("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");
    private static readonly Guid MmDeviceEnumeratorClsid = new("BCDE0395-E52F-467C-8E3D-C4579291692E");

    /// <summary>A mixer level further than this from what Borderless set was changed by the user.</summary>
    internal const float LearnThreshold = 0.005f;

    private readonly Dictionary<int, ProcessAudio> _processes = new();
    private readonly LoweredAudioStore? _store;
    private readonly object _gate = new();
    private bool _disposed;

    public AudioMuteService(LoweredAudioStore? store = null) => _store = store;

    /// <summary>Raised (process id, percent 5-100) when the user changed a lowered game's level in the mixer.</summary>
    public event Action<int, int>? BackgroundVolumeLearned;

    /// <param name="background">null = in front, 0 = mute, 1-100 = lowered to percent.</param>
    /// <param name="front">Level while in front; null = put back the level read before lowering.</param>
    public void SetVolume(int processId, int? background, int? front)
    {
        var target = new AudioTarget(background, background is null ? front : null);
        lock (_gate)
        {
            if (_processes.TryGetValue(processId, out var state) && state.Target == target)
            {
                return;
            }

            if (state is null)
            {
                state = new ProcessAudio();
                _processes[processId] = state;
            }

            // Read fresh at every lowering; changing the level while already lowered keeps the first read.
            if (background is not null && state.Target.Background is null)
            {
                state.Original = null;
            }

            state.Target = target;
            state.Sessions.Clear();
            Sync(processId, state, learn: false);
        }
    }

    /// <summary>Puts the level read before lowering back and forgets the process (rule off, deleted, process gone).</summary>
    public void Clear(int processId)
    {
        lock (_gate)
        {
            if (_processes.Remove(processId, out var state))
            {
                Restore(processId, state.Original);
            }
            else
            {
                Restore(processId, null);
            }
        }
    }

    /// <summary>Gives sessions that appeared since the last switch their level and learns mixer changes while lowered.</summary>
    public void Refresh()
    {
        List<(int ProcessId, int Percent)> learned = [];
        lock (_gate)
        {
            foreach (var (processId, state) in _processes)
            {
                if (Sync(processId, state, learn: true) is { } percent)
                {
                    learned.Add((processId, percent));
                }
            }
        }

        foreach (var (processId, percent) in learned)
        {
            BackgroundVolumeLearned?.Invoke(processId, percent);
        }
    }

    /// <summary>The level the game plays at in front: the one read before lowering while lowered, else its mixer level now.</summary>
    public float? ReadFrontLevel(int processId)
    {
        lock (_gate)
        {
            if (_processes.TryGetValue(processId, out var state) && state.Target.Background is not null && state.Original is { } original)
            {
                return original;
            }
        }

        float? level = null;
        WalkSessions(processId, (volume, _) =>
        {
            level ??= TryGetLevel(volume);
            return true;
        });
        return level;
    }

    /// <summary>Startup: puts back a level a previous run left lowered.</summary>
    public void RestoreLevel(int processId, float level) => Restore(processId, level);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        lock (_gate)
        {
            foreach (var (processId, state) in _processes)
            {
                Restore(processId, state.Original);
            }

            _processes.Clear();
        }
    }

    private void Restore(int processId, float? level)
    {
        WalkSessions(processId, (volume, _) =>
        {
            var ok = level is not { } l || SetLevel(volume, l);
            return SetMute(volume, false) && ok;
        });
        _store?.Remove(processId);
    }

    /// <summary>Applies the target to sessions not set yet; returns a learned percent when a set session was changed by the user.</summary>
    private int? Sync(int processId, ProcessAudio state, bool learn)
    {
        var target = state.Target;
        int? learned = null;
        WalkSessions(processId, (volume, id) =>
        {
            if (state.Sessions.TryGetValue(id, out var set))
            {
                if (learn && learned is null && TryGetLevel(volume) is { } current && ShouldLearn(state.Target, true, set, current))
                {
                    state.Sessions[id] = current;
                    learned = LearnedPercent(current);
                }

                return true;
            }

            bool ok;
            float level;
            if (target.Background is { } percent)
            {
                state.Original ??= TryGetLevel(volume);
                level = percent > 0 ? LoweredLevel(state.Original ?? 1f, percent) : state.Original ?? 1f;
                ok = (percent == 0 || SetLevel(volume, level)) & SetMute(volume, percent == 0);
            }
            else
            {
                var front = FrontLevel(target.Front, state.Original);
                level = front ?? TryGetLevel(volume) ?? 1f;
                ok = (front is null || SetLevel(volume, level)) & SetMute(volume, false);
            }

            if (ok)
            {
                state.Sessions[id] = level;
            }

            return ok;
        });

        if (learned is { } p)
        {
            // The rule gets this value back from the engine: equal target, so nothing is re-applied.
            state.Target = target with { Background = p };
        }

        if (target.Background is { } bg && state.Original is { } original)
        {
            _store?.Set(processId, original, bg == 0);
        }
        else if (target.Background is null)
        {
            _store?.Remove(processId);
        }

        return learned;
    }

    /// <summary>Never raises a session above the level it had: 30% on an app already at 20% leaves it at 20%.</summary>
    internal static float LoweredLevel(float original, int percent) => Math.Min(original, percent / 100f);

    /// <summary>In front: the rule's level when set, else the level read before lowering (null = leave the level).</summary>
    internal static float? FrontLevel(int? frontPercent, float? original) =>
        frontPercent is { } percent ? Math.Clamp(percent, 5, 100) / 100f : original;

    /// <summary>Only a lowered (not muted) session Borderless already set, moved away from what it set, is learned.</summary>
    internal static bool ShouldLearn(AudioTarget target, bool knownSession, float set, float current) =>
        knownSession && target.Background is > 0 && Math.Abs(current - set) > LearnThreshold;

    internal static int LearnedPercent(float level) => Math.Clamp((int)Math.Round(level * 100f), 5, 100);

    internal readonly record struct AudioTarget(int? Background, int? Front);

    private sealed class ProcessAudio
    {
        public AudioTarget Target;

        // Mixer level read before lowering; kept while in front so late sessions get it too.
        public float? Original;

        // Sessions already set for Target, by instance id: the level they have (set or adopted).
        public readonly Dictionary<string, float> Sessions = new(StringComparer.Ordinal);
    }

    private delegate bool SessionVisitor(IntPtr volume, string instanceId);

    /// <summary>Visits the ISimpleAudioVolume and instance id of each session of the process; true if any visit returned true.</summary>
    // Raw COM vtable calls (NativeAOT has no built-in COM interop). Slots per mmdeviceapi.h / audiopolicy.h.
    private static unsafe bool WalkSessions(int processId, SessionVisitor visit)
    {
        var initHr = CoInitializeEx(IntPtr.Zero, CoInitMultithreaded);
        IntPtr enumerator = 0, device = 0, manager = 0, sessions = 0;
        var any = false;
        try
        {
            var clsid = MmDeviceEnumeratorClsid;
            var iid = MmDeviceEnumeratorIid;
            if (CoCreateInstance(&clsid, IntPtr.Zero, ClsCtxInProcServer, &iid, &enumerator) != 0)
            {
                return false;
            }

            // IMMDeviceEnumerator::GetDefaultAudioEndpoint (slot 4)
            if (Call<int, int, IntPtr>(enumerator, 4, EDataFlowRender, ERoleMultimedia, &device) != 0 || device == 0)
            {
                return false;
            }

            // IMMDevice::Activate (slot 3)
            var managerIid = AudioSessionManager2Iid;
            var activate = (delegate* unmanaged[Stdcall]<IntPtr, Guid*, uint, IntPtr, IntPtr*, int>)Slot(device, 3);
            if (activate(device, &managerIid, ClsCtxInProcServer, IntPtr.Zero, &manager) != 0 || manager == 0)
            {
                return false;
            }

            // IAudioSessionManager2::GetSessionEnumerator (slot 5)
            var getEnum = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(manager, 5);
            if (getEnum(manager, &sessions) != 0 || sessions == 0)
            {
                return false;
            }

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

                IntPtr control2 = 0, volume = 0;
                try
                {
                    var control2Iid = AudioSessionControl2Iid;
                    if (Marshal.QueryInterface(control, in control2Iid, out control2) != 0)
                    {
                        continue;
                    }

                    // IAudioSessionControl2::GetProcessId (slot 14)
                    uint sessionPid = 0;
                    var getPid = (delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)Slot(control2, 14);
                    if (getPid(control2, &sessionPid) != 0 || (int)sessionPid != processId)
                    {
                        continue;
                    }

                    // IAudioSessionControl2::GetSessionInstanceIdentifier (slot 13): unique per session, freed with CoTaskMemFree.
                    IntPtr idPtr = 0;
                    var getInstanceId = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(control2, 13);
                    var instanceId = getInstanceId(control2, &idPtr) == 0 && idPtr != 0
                        ? Marshal.PtrToStringUni(idPtr) ?? $"#{i}"
                        : $"#{i}";
                    Marshal.FreeCoTaskMem(idPtr);

                    var volumeIid = SimpleAudioVolumeIid;
                    if (Marshal.QueryInterface(control, in volumeIid, out volume) != 0)
                    {
                        continue;
                    }

                    any |= visit(volume, instanceId);
                }
                finally
                {
                    Release(volume);
                    Release(control2);
                    Release(control);
                }
            }
        }
        catch
        {
            // Audio sessions come and go; ignore transient COM failures.
        }
        finally
        {
            Release(sessions);
            Release(manager);
            Release(device);
            Release(enumerator);
            if (initHr >= 0)
            {
                CoUninitialize(); // balanced only when this call initialized COM (S_OK / S_FALSE)
            }
        }

        return any;
    }

    // ISimpleAudioVolume: SetMasterVolume (3), GetMasterVolume (4), SetMute (5)
    private static unsafe bool SetLevel(IntPtr volume, float level)
    {
        var eventContext = Guid.Empty;
        return ((delegate* unmanaged[Stdcall]<IntPtr, float, Guid*, int>)Slot(volume, 3))(volume, level, &eventContext) == 0;
    }

    private static unsafe float? TryGetLevel(IntPtr volume)
    {
        float level;
        return ((delegate* unmanaged[Stdcall]<IntPtr, float*, int>)Slot(volume, 4))(volume, &level) == 0 ? level : null;
    }

    private static unsafe bool SetMute(IntPtr volume, bool mute)
    {
        var eventContext = Guid.Empty;
        return ((delegate* unmanaged[Stdcall]<IntPtr, int, Guid*, int>)Slot(volume, 5))(volume, mute ? 1 : 0, &eventContext) == 0;
    }

    private static unsafe IntPtr Slot(IntPtr comObject, int index) => (*(IntPtr**)comObject)[index];

    private static unsafe int Call<T1, T2, T3>(IntPtr comObject, int slot, T1 a, T2 b, T3* c)
        where T1 : unmanaged
        where T2 : unmanaged
        where T3 : unmanaged =>
        ((delegate* unmanaged[Stdcall]<IntPtr, T1, T2, T3*, int>)Slot(comObject, slot))(comObject, a, b, c);

    private static void Release(IntPtr comObject)
    {
        if (comObject != 0)
        {
            Marshal.Release(comObject);
        }
    }

    private const int EDataFlowRender = 0;
    private const int ERoleMultimedia = 1;
    private const uint ClsCtxInProcServer = 0x1;
    private const uint CoInitMultithreaded = 0x0;

    private static readonly Guid MmDeviceEnumeratorIid = new("A95664D2-9614-4F35-A746-DE8DB63617E6");
    private static readonly Guid AudioSessionControl2Iid = new("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D");
    private static readonly Guid SimpleAudioVolumeIid = new("87CE5498-68D6-44E5-9215-6DA47EF883D8");

    [DllImport("ole32.dll")]
    private static extern unsafe int CoCreateInstance(Guid* clsid, IntPtr outer, uint context, Guid* iid, IntPtr* instance);

    [DllImport("ole32.dll")]
    private static extern int CoInitializeEx(IntPtr reserved, uint coInit);

    [DllImport("ole32.dll")]
    private static extern void CoUninitialize();
}
