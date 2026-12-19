using System.IO;
using System.Text;
using Borderless.App.Helpers;
using Borderless.App.Models;
using Borderless.App.Native;

namespace Borderless.App.Services;

/// <summary>
/// Polls top-level windows off the UI thread and applies matching process rules.
/// </summary>
public sealed class RuleEngineService : IDisposable
{
    private const int PidCacheTtlMs = 10_000;

    private readonly WindowStyleService _windowStyleService;
    private readonly AudioMuteService _audioMuteService;
    private readonly InputCaptureService _inputCaptureService;
    private readonly FrontEffectsService _frontEffects;
    private readonly System.Threading.Timer _timer;
    private readonly int _ownProcessId = Environment.ProcessId;
    private readonly object _rulesGate = new();
    private readonly Dictionary<int, CachedExe> _pidExeCache = new();
    private readonly StringBuilder _titleBuffer = new(512);
    private IReadOnlyList<ProcessRule> _rules = [];
    private readonly HashSet<int> _muteTrackedPids = [];
    private List<WindowMatch> _lastMatches = [];
    private int _tickRunning;
    private int _tickAgain;
    private bool _paused;
    private nint _lastWindow;
    private nint _frontWindow;
    private bool _disposed;

    // Rooted here: Windows calls it until UnhookWinEvent.
    private readonly NativeMethods.WinEventProc _onForeground;
    private IntPtr _foregroundHook;

    /// <summary>
    /// Fired on the UI thread after each apply pass with live statuses for matched rule ids.
    /// Missing ids are idle (no matching process this tick).
    /// </summary>
    public event Action<IReadOnlyDictionary<Guid, RuleLiveStatus>>? RuleStatusesChanged;

    /// <summary>Fired on the UI thread when the user changed a lowered game's level in the mixer: the rules that lowered it and the new percent.</summary>
    public event Action<IReadOnlyList<Guid>, int>? BackgroundVolumeLearned;

    /// <summary>Fired on the UI thread when <see cref="LastWindow"/> becomes available or goes away.</summary>
    public event Action? LastWindowChanged;

    /// <summary>The last app window that was in front, not Borderless or the Windows shell; 0 when there is none or it has closed.</summary>
    public nint LastWindow => _lastWindow;

    public RuleEngineService(
        WindowStyleService windowStyleService,
        AudioMuteService audioMuteService,
        InputCaptureService inputCaptureService,
        FrontEffectsService frontEffects,
        DisplayModeService displayModes)
    {
        _windowStyleService = windowStyleService;
        _audioMuteService = audioMuteService;
        _inputCaptureService = inputCaptureService;
        _frontEffects = frontEffects;
        DisplayModes = displayModes;
        _audioMuteService.BackgroundVolumeLearned += OnBackgroundVolumeLearned;
        // Tick on the UI thread.
        _timer = new System.Threading.Timer(_ => UiDispatch.Post(QueueTick));
        _onForeground = (_, _, hwnd, _, _, _, _) => OnForegroundChanged(hwnd);
    }

    public DisplayModeService DisplayModes { get; }

    /// <summary>Executable names and level (percent) for rules with "Lower other apps". Set on the UI thread.</summary>
    public (IReadOnlyList<string> Names, int Percent) OtherApps { get; set; } = ([], 30);

    public Task<IReadOnlyList<string>> ReadAudioAppPathsAsync() => _audioMuteService.ReadAppPathsAsync();

    public void UpdateRules(IEnumerable<ProcessRule> rules)
    {
        var enabled = rules.Where(r => r.IsEnabled).ToList();
        lock (_rulesGate)
        {
            _rules = enabled;
        }
    }

    /// <summary>
    /// Pausing frees the cursor and puts volumes and resolutions back; window styles and menus stay as they are. Call on the UI thread.
    /// </summary>
    public bool IsPaused
    {
        get => _paused;
        set
        {
            _paused = value;
            if (!value)
            {
                ApplyNow();
                return;
            }

            _inputCaptureService.SyncActiveWindows(_lastMatches.Select(m => m.Hwnd).ToHashSet(), 0, false, false);
            ClearMuteTracking();
            RuleStatusesChanged?.Invoke(new Dictionary<Guid, RuleLiveStatus>());
        }
    }

    /// <summary>Applies the rules now instead of on the next tick. Call on the UI thread.</summary>
    public void ApplyNow()
    {
        Volatile.Write(ref _tickAgain, 1);
        QueueTick();
    }

    /// <summary>The rule for a window: the one the engine applies, else a disabled one that would match.</summary>
    internal static ProcessRule? FindRule(IReadOnlyCollection<ProcessRule> rules, string title, string? executableName) =>
        rules.FirstOrDefault(r => r.IsEnabled && r.Matches(title, executableName))
        ?? rules.FirstOrDefault(r => r.Matches(title, executableName));

    /// <summary>Title and executable of a window rules can apply to, else null.</summary>
    internal static AppWindow? ReadAppWindow(nint hwnd)
    {
        if (!IsTopLevelAppWindow(hwnd) || NativeMethods.ReadTitle(hwnd) is not { Length: > 0 } title)
        {
            return null;
        }

        NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
        return (int)pid == Environment.ProcessId
            ? null
            : new AppWindow(title, NativeMethods.TryGetProcessFileName((int)pid) ?? string.Empty);
    }

    /// <summary>Taskbar, desktop, tray overflow, Alt+Tab, Start, search and the other shell panels.</summary>
    internal static bool IsShellWindow(string className, string executableName) =>
        className is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "NotifyIconOverflowWindow" or "TopLevelWindowForOverflowXamlIsland"
            or "Progman" or "WorkerW" or "XamlExplorerHostIslandWindow" or "MultitaskingViewFrame" or "TaskSwitcherWnd" or "ForegroundStaging"
        || executableName.ToLowerInvariant() is "startmenuexperiencehost.exe" or "searchhost.exe" or "searchapp.exe"
            or "shellexperiencehost.exe" or "shellhost.exe" or "textinputhost.exe" or "lockapp.exe";

    /// <summary>Process id the rule matched on the last tick, if any.</summary>
    public int? FindProcess(Guid ruleId) =>
        _lastMatches.Where(m => m.Rule.Id == ruleId).Select(m => (int?)m.ProcessId).FirstOrDefault();

    public float? ReadFrontLevel(int processId) => _audioMuteService.ReadFrontLevel(processId);

    /// <summary>Call on the UI thread: the foreground hook is delivered through its message loop.</summary>
    public void Start()
    {
        _timer.Change(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
        if (_foregroundHook == IntPtr.Zero)
        {
            _foregroundHook = NativeMethods.SetWinEventHook(
                NativeMethods.EventSystemForeground, NativeMethods.EventSystemForeground, IntPtr.Zero, _onForeground, 0, 0, NativeMethods.WinEventOutOfContext);
        }
    }

    public void Stop() => _timer.Change(Timeout.Infinite, Timeout.Infinite);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
        if (_foregroundHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(_foregroundHook);
            _foregroundHook = IntPtr.Zero;
        }

        _inputCaptureService.Dispose();
        _frontEffects.Dispose();
        DisplayModes.Dispose();
        _audioMuteService.Dispose();
    }

    private void QueueTick()
    {
        // Also here, not only in the hook: a window can get its title after it came to the front, or close.
        TrackLastWindow(NativeMethods.GetForegroundWindow());
        if (_paused || Interlocked.Exchange(ref _tickRunning, 1) == 1)
        {
            return;
        }

        Volatile.Write(ref _tickAgain, 0);
        _ = Task.Run(TickWorker);
    }

    private void EndTick()
    {
        Interlocked.Exchange(ref _tickRunning, 0);
        if (Volatile.Read(ref _tickAgain) == 1)
        {
            UiDispatch.Post(QueueTick);
        }
    }

    private void TickWorker()
    {
        var posted = false;
        try
        {
            IReadOnlyList<ProcessRule> rules;
            lock (_rulesGate)
            {
                rules = _rules;
            }

            if (rules.Count == 0)
            {
                UiDispatch.Post(() =>
                {
                    try
                    {
                        if (_disposed || _paused)
                        {
                            return;
                        }

                        _windowStyleService.SyncActiveWindows([]);
                        ClearMuteTracking();
                        _inputCaptureService.SyncActiveWindows([], 0, false, false);
                        RuleStatusesChanged?.Invoke(new Dictionary<Guid, RuleLiveStatus>());
                    }
                    finally
                    {
                        EndTick();
                    }
                });
                posted = true;
                return;
            }

            var foreground = NativeMethods.GetForegroundWindow();
            var matches = new List<WindowMatch>();
            var matchedMutePids = new HashSet<int>();
            var now = Environment.TickCount64;
            PrunePidCache(now);

            NativeMethods.EnumWindows((hwnd, _) =>
            {
                if (!IsTopLevelAppWindow(hwnd))
                {
                    return true;
                }

                var title = GetWindowTitle(hwnd);
                if (string.IsNullOrWhiteSpace(title))
                {
                    return true;
                }

                NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
                if ((int)pid == _ownProcessId)
                {
                    return true;
                }

                var executableName = TryGetExecutableName((int)pid, now);
                var rule = rules.FirstOrDefault(r => r.Matches(title, executableName));
                if (rule is null)
                {
                    return true;
                }

                matches.Add(new WindowMatch(hwnd, (int)pid, executableName, rule, hwnd == foreground));
                if (rule.MuteInBackground)
                {
                    matchedMutePids.Add((int)pid);
                }

                return true;
            }, IntPtr.Zero);

            // Win32 style + Core Audio COM — marshal to UI/STA dispatcher.
            UiDispatch.Post(() =>
            {
                try
                {
                    ApplyMatches(matches, matchedMutePids);
                }
                finally
                {
                    EndTick();
                }
            });
            posted = true;
        }
        finally
        {
            if (!posted)
            {
                EndTick();
            }
        }
    }

    // Same filter as Alt+Tab: dialogs owned by the game and tool windows are not the game window.
    private static bool IsTopLevelAppWindow(nint hwnd) =>
        NativeMethods.IsWindowVisible(hwnd)
        && NativeMethods.GetWindow(hwnd, NativeMethods.GwOwner) == IntPtr.Zero
        && (NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GwlExStyle).ToInt64() & NativeMethods.WsExToolWindow) == 0;

    private void TrackLastWindow(nint hwnd)
    {
        if (_disposed)
        {
            return;
        }

        var had = _lastWindow != 0;
        if (hwnd != _lastWindow
            && ReadAppWindow(hwnd) is { } window
            && !IsShellWindow(NativeMethods.ReadClassName(hwnd), window.ExecutableName))
        {
            _lastWindow = hwnd;
        }
        else if (!NativeMethods.IsWindow(_lastWindow))
        {
            _lastWindow = 0;
        }

        if (had != (_lastWindow != 0))
        {
            LastWindowChanged?.Invoke();
        }
    }

    private void ApplyMatches(List<WindowMatch> matches, HashSet<int> matchedMutePids)
    {
        if (_disposed || _paused)
        {
            return;
        }

        _lastMatches = matches;

        var activeHwnds = new HashSet<nint>(matches.Count);
        var foregroundHwnd = nint.Zero;
        var foregroundWantsClip = false;
        var foregroundWantsHide = false;

        foreach (var match in matches)
        {
            activeHwnds.Add(match.Hwnd);
            if (match.IsForeground)
            {
                foregroundHwnd = match.Hwnd;
                foregroundWantsClip = match.Rule.LockCursor;
                foregroundWantsHide = match.Rule.HideCursor;
            }
        }

        IReadOnlyList<ProcessRule> rules;
        lock (_rulesGate)
        {
            rules = _rules;
        }

        // Before the windows are placed, so Max size fills the new resolution with one move.
        DisplayModes.Sync(rules, matches.Select(m => m.Rule.Id).ToHashSet(), Environment.TickCount64);
        _windowStyleService.SyncActiveWindows(activeHwnds);
        _inputCaptureService.SyncActiveWindows(
            activeHwnds,
            foregroundHwnd,
            foregroundWantsClip,
            foregroundWantsHide);

        var statuses = new Dictionary<Guid, RuleLiveStatus>();
        foreach (var match in matches)
        {
            try
            {
                _windowStyleService.ApplyVideo(match.Hwnd, match.Rule);
                _inputCaptureService.Apply(match.Hwnd, match.Rule, match.IsForeground);

                if (!statuses.TryGetValue(match.Rule.Id, out var existing) || existing != RuleLiveStatus.Error)
                {
                    statuses[match.Rule.Id] = RuleLiveStatus.Active;
                }
            }
            catch
            {
                statuses[match.Rule.Id] = RuleLiveStatus.Error;
            }
        }

        // The foreground now, not the one read when this tick started, so it never undoes a newer hook switch.
        var front = NativeMethods.GetForegroundWindow();
        ApplyVolumes(matches, front, statuses);

        foreach (var stalePid in _muteTrackedPids.Except(matchedMutePids).ToList())
        {
            _audioMuteService.Clear(stalePid);
        }

        _muteTrackedPids.Clear();
        foreach (var pid in matchedMutePids)
        {
            _muteTrackedPids.Add(pid);
        }

        ApplyFront(matches, front);
        RuleStatusesChanged?.Invoke(statuses);
    }

    /// <summary>Focus moved: switch everything that follows the game in front now instead of on the next tick (equal targets are no-ops).</summary>
    private void OnForegroundChanged(nint hwnd)
    {
        TrackLastWindow(hwnd);
        if (!_disposed && _lastMatches.Count > 0)
        {
            ApplyVolumes(_lastMatches, hwnd, null);
            ApplyFront(_lastMatches, hwnd);
        }
    }

    private void ApplyFront(List<WindowMatch> matches, nint foreground)
    {
        // No window is in front for a moment during a switch, and while a UAC prompt is up: not a switch away.
        _frontWindow = foreground == 0 ? _frontWindow : foreground;
        var front = matches.FirstOrDefault(m => m.Hwnd == _frontWindow);
        _audioMuteService.LowerOtherApps(front.Rule is { LowerOtherApps: true }
            ? LowerApps.For(OtherApps.Names, OtherApps.Percent, front.ExecutableName, matches.Where(m => m.Rule.MuteInBackground).Select(m => m.ExecutableName))
            : null);
        _frontEffects.Apply(front.Rule, front.ProcessId, front.Hwnd);
    }

    // Volume is per process: one focused window keeps the whole process at its normal level,
    // even when the same process has other (background) windows that match. Quietest rule wins.
    private void ApplyVolumes(List<WindowMatch> matches, nint foreground, Dictionary<Guid, RuleLiveStatus>? statuses)
    {
        foreach (var process in matches.Where(m => m.Rule.MuteInBackground).GroupBy(m => m.ProcessId))
        {
            try
            {
                var front = process.Where(m => m.Hwnd == foreground).Select(m => m.Rule).FirstOrDefault();
                _audioMuteService.SetVolume(
                    process.Key,
                    front is null ? process.Min(m => Math.Clamp(m.Rule.BackgroundVolume, 0, 100)) : null,
                    front is null ? null : FrontVolume(front));
            }
            catch
            {
                if (statuses is not null)
                {
                    foreach (var match in process)
                    {
                        statuses[match.Rule.Id] = RuleLiveStatus.Error;
                    }
                }
            }
        }
    }

    /// <summary>The in-front level only counts in Custom mode; Mute and a null level put back the level read before lowering.</summary>
    internal static int? FrontVolume(ProcessRule rule) =>
        rule.MuteInBackground && rule.BackgroundVolume > 0 ? rule.ForegroundVolume : null;

    private void OnBackgroundVolumeLearned(int processId, int percent)
    {
        var ruleIds = _lastMatches
            .Where(m => m.ProcessId == processId && m.Rule.MuteInBackground && m.Rule.BackgroundVolume > 0)
            .Select(m => m.Rule.Id)
            .Distinct()
            .ToList();
        if (ruleIds.Count > 0)
        {
            BackgroundVolumeLearned?.Invoke(ruleIds, percent);
        }
    }

    private void ClearMuteTracking()
    {
        _lastMatches = [];
        foreach (var pid in _muteTrackedPids.ToList())
        {
            _audioMuteService.Clear(pid);
        }

        _muteTrackedPids.Clear();
        _audioMuteService.LowerOtherApps(null);
        _frontEffects.Release();
        DisplayModes.Release();
    }

    private string GetWindowTitle(nint hwnd)
    {
        _titleBuffer.Clear();
        _titleBuffer.EnsureCapacity(512);
        _ = NativeMethods.GetWindowText(hwnd, _titleBuffer, _titleBuffer.Capacity);
        return _titleBuffer.ToString();
    }

    private string? TryGetExecutableName(int processId, long now)
    {
        if (_pidExeCache.TryGetValue(processId, out var cached) && cached.ExpiresAt > now)
        {
            return cached.Name;
        }

        var name = NativeMethods.TryGetProcessFileName(processId);
        _pidExeCache[processId] = new CachedExe(name, now + PidCacheTtlMs);
        return name;
    }

    private void PrunePidCache(long now)
    {
        if (_pidExeCache.Count < 64)
        {
            return;
        }

        foreach (var pid in _pidExeCache.Where(kv => kv.Value.ExpiresAt <= now).Select(kv => kv.Key).ToList())
        {
            _pidExeCache.Remove(pid);
        }
    }

    private readonly record struct WindowMatch(nint Hwnd, int ProcessId, string? ExecutableName, ProcessRule Rule, bool IsForeground);

    private readonly record struct CachedExe(string? Name, long ExpiresAt);
}

/// <summary>What a rule matches on: a window's title and its process' file name (empty when it can't be read).</summary>
public readonly record struct AppWindow(string Title, string ExecutableName);
