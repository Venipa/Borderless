using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using Borderless.App.Helpers;
using Borderless.App.Localization;
using Borderless.App.Models;
using Borderless.App.Native;
using Borderless.App.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Borderless.App.ViewModels;

public sealed partial class RuleEditorViewModel : ObservableObject
{
    private readonly ProcessCatalogService _processCatalog;
    private readonly Func<Guid, string, Task<int?>>? _readLiveLevel;
    private bool _readingLiveLevel;
    private RuleEditState _baseline;
    private CancellationTokenSource? _refreshCts;
    private int _refreshVersion;
    private bool _dimensionDialogFromToggle;
    private bool _syncingExclusive;

    public Guid RuleId { get; }

    [ObservableProperty]
    private string _windowTitle = string.Empty;

    [ObservableProperty]
    private TitleMode _titleMode;

    [ObservableProperty]
    private string _executableName = string.Empty;

    [ObservableProperty]
    private MatchCondition _matchCondition = MatchCondition.Both;

    [ObservableProperty]
    private bool _isBorderless = true;

    [ObservableProperty]
    private bool _isAlwaysOnTop;

    [ObservableProperty]
    private bool _isExpandToScreen = true;

    [ObservableProperty]
    private bool _useCustomDimension;

    [ObservableProperty]
    private int _customX;

    [ObservableProperty]
    private int _customY;

    [ObservableProperty]
    private int _customWidth;

    [ObservableProperty]
    private int _customHeight;

    [ObservableProperty]
    private bool _muteInBackground;

    [ObservableProperty]
    private int _backgroundVolume;

    /// <summary>Null = put back the level the game had before it was lowered.</summary>
    [ObservableProperty]
    private int? _foregroundVolume;

    /// <summary>The running game's in-front level, shown while <see cref="ForegroundVolume"/> is null; never saved.</summary>
    [ObservableProperty]
    private int? _liveForegroundVolume;

    [ObservableProperty]
    private bool _lockCursor;

    [ObservableProperty]
    private bool _hideCursor;

    [ObservableProperty]
    private bool _removeGameMenus;

    /// <summary>Device interface path of the chosen monitor; empty = the one the window is on.</summary>
    [ObservableProperty]
    private string _monitorId = string.Empty;

    [ObservableProperty]
    private DisplayMode _resolution = DisplayMode.Unchanged;

    [ObservableProperty]
    private bool _hideTaskbar;

    [ObservableProperty]
    private bool _lowerOtherApps;

    [ObservableProperty]
    private GamePriority _priority;

    [ObservableProperty]
    private string _powerPlan = string.Empty;

    [ObservableProperty]
    private bool _isEnabled = true;

    /// <summary>See <see cref="ProcessRule.Profile"/>.</summary>
    [ObservableProperty]
    private string _profile = string.Empty;

    public bool IsFollowing => Profile.Length > 0;

    [ObservableProperty]
    private string? _validationMessage;

    [ObservableProperty]
    private bool _isDimensionDialogOpen;

    [ObservableProperty]
    private double _draftX;

    [ObservableProperty]
    private double _draftY;

    [ObservableProperty]
    private double _draftWidth;

    [ObservableProperty]
    private double _draftHeight;

    // Replaced as a whole: one refresh per change instead of one per row.
    public IReadOnlyList<ProcessSuggestion> AllProcesses { get; private set; } = [];

    [ObservableProperty]
    private IReadOnlyList<ProcessSuggestion> _filteredProcesses = [];

    public IReadOnlyList<MatchConditionOption> MatchConditionOptions { get; } = MatchConditionOption.CreateAll();

    [ObservableProperty]
    private bool _isProcessPickerOpen;

    /// <summary>The program and window title flyout under the page title.</summary>
    [ObservableProperty]
    private bool _isMatchOpen;

    public string DialogTitle { get; }

    public string WindowTitlePlaceholder =>
        TitleMode == TitleMode.Regex ? Loc.Get("WindowTitlePlaceholderRegex") : Loc.Get("WindowTitleAny");

    public string MatchConditionToolTip =>
        MatchConditionOption.Find(MatchConditionOptions, MatchCondition).FormattedToolTip;

    public string CustomDimensionSummary
    {
        get
        {
            var (screenW, screenH) = ScreenSize();
            var width = CustomWidth > 0 ? CustomWidth : screenW;
            var height = CustomHeight > 0 ? CustomHeight : screenH;
            return string.Format(Loc.Get("CustomDimensionSummaryFormat"), CustomX, CustomY, width, height);
        }
    }

    private (int Width, int Height) ScreenSize() =>
        Monitors.Find(Monitors.List(), MonitorId) is { } monitor ? (monitor.Width, monitor.Height) : WindowStyleService.GetPrimaryMonitorSize();

    public RuleEditorViewModel(ProcessCatalogService processCatalog, RuleDefaults defaults, Func<Guid, string, Task<int?>>? readLiveLevel = null)
    {
        _processCatalog = processCatalog;
        _readLiveLevel = readLiveLevel;
        RuleId = Guid.NewGuid();
        DialogTitle = Loc.Get("AddRuleTitle");
        MatchCondition = WithoutAnd(defaults.MatchCondition);
        IsBorderless = defaults.IsBorderless;
        IsAlwaysOnTop = defaults.IsAlwaysOnTop;
        MuteInBackground = defaults.MuteInBackground;
        BackgroundVolume = defaults.BackgroundVolume;
        ForegroundVolume = defaults.ForegroundVolume;
        LockCursor = defaults.LockCursor;
        HideCursor = defaults.HideCursor;
        RemoveGameMenus = defaults.RemoveGameMenus;
        HideTaskbar = defaults.HideTaskbar;
        LowerOtherApps = defaults.LowerOtherApps;
        Priority = defaults.Priority;
        PowerPlan = defaults.PowerPlan;
        IsEnabled = defaults.IsEnabled;
        IsExpandToScreen = defaults.IsExpandToScreen;
        Profile = ProcessRule.ActiveProfileKey;
        _baseline = CaptureState();
        RefreshLiveLevel();
    }

    public RuleEditorViewModel(ProcessCatalogService processCatalog, ProcessRule rule, Func<Guid, string, Task<int?>>? readLiveLevel = null)
    {
        _processCatalog = processCatalog;
        _readLiveLevel = readLiveLevel;
        RuleId = rule.Id;
        WindowTitle = rule.WindowTitle;
        TitleMode = rule.TitleMode;
        ExecutableName = rule.ExecutableName;
        MatchCondition = WithoutAnd(rule.MatchCondition);
        IsBorderless = rule.IsBorderless;
        IsAlwaysOnTop = rule.IsAlwaysOnTop;
        MuteInBackground = rule.MuteInBackground;
        BackgroundVolume = rule.BackgroundVolume;
        ForegroundVolume = rule.ForegroundVolume;
        LockCursor = rule.LockCursor;
        HideCursor = rule.HideCursor;
        RemoveGameMenus = rule.RemoveGameMenus;
        MonitorId = rule.MonitorId ?? string.Empty;
        Resolution = rule.Resolution;
        HideTaskbar = rule.HideTaskbar;
        LowerOtherApps = rule.LowerOtherApps;
        Priority = rule.Priority;
        PowerPlan = rule.PowerPlan ?? string.Empty;
        IsEnabled = rule.IsEnabled;
        Profile = rule.Profile ?? string.Empty;
        CustomX = rule.CustomX;
        CustomY = rule.CustomY;
        CustomWidth = rule.CustomWidth;
        CustomHeight = rule.CustomHeight;
        DialogTitle = rule.DisplayName;
        ApplyExclusiveSizeMode(rule.UseCustomDimension, rule.IsExpandToScreen);
        _baseline = CaptureState();
        RefreshLiveLevel();
    }

    private void ApplyExclusiveSizeMode(bool useCustom, bool expandToScreen)
    {
        _syncingExclusive = true;
        if (useCustom)
        {
            UseCustomDimension = true;
            IsExpandToScreen = false;
        }
        else
        {
            UseCustomDimension = false;
            IsExpandToScreen = expandToScreen;
        }

        _syncingExclusive = false;
    }

    public Task RefreshProcessSnapshotAsync()
    {
        _refreshCts?.Cancel();
        _refreshCts?.Dispose();
        _refreshCts = new CancellationTokenSource();
        return RefreshProcessSnapshotCoreAsync(_refreshCts.Token);
    }

    // The program alone picks the game; window titles change with versions and scenes.
    public void SelectProcess(ProcessSuggestion suggestion)
    {
        ExecutableName = suggestion.ExecutableName ?? string.Empty;
        IsProcessPickerOpen = false;
        RefreshFilteredProcesses();
    }

    public void OpenProcessPicker()
    {
        RefreshFilteredProcesses();
        IsProcessPickerOpen = true;
    }

    public void CloseProcessPicker()
    {
        IsProcessPickerOpen = false;
    }

    public bool IsDirty => CaptureState() != _baseline;

    private RuleEditState CaptureState() => new(
        WindowTitle,
        TitleMode,
        ExecutableName,
        MatchCondition,
        IsBorderless,
        IsAlwaysOnTop,
        IsExpandToScreen,
        UseCustomDimension,
        CustomX,
        CustomY,
        CustomWidth,
        CustomHeight,
        MuteInBackground,
        BackgroundVolume,
        ForegroundVolume,
        LockCursor,
        HideCursor,
        RemoveGameMenus,
        MonitorId,
        Resolution,
        HideTaskbar,
        LowerOtherApps,
        Priority,
        PowerPlan,
        IsEnabled,
        Profile);

    private readonly record struct RuleEditState(
        string WindowTitle,
        TitleMode TitleMode,
        string ExecutableName,
        MatchCondition MatchCondition,
        bool IsBorderless,
        bool IsAlwaysOnTop,
        bool IsExpandToScreen,
        bool UseCustomDimension,
        int CustomX,
        int CustomY,
        int CustomWidth,
        int CustomHeight,
        bool MuteInBackground,
        int BackgroundVolume,
        int? ForegroundVolume,
        bool LockCursor,
        bool HideCursor,
        bool RemoveGameMenus,
        string MonitorId,
        DisplayMode Resolution,
        bool HideTaskbar,
        bool LowerOtherApps,
        GamePriority Priority,
        string PowerPlan,
        bool IsEnabled,
        string Profile);

    partial void OnExecutableNameChanged(string value)
    {
        RefreshFilteredProcesses();
        RefreshLiveLevel();
    }

    /// <summary>The game this rule targets, named in the live dot's tooltip.</summary>
    public string LiveLevelTooltip =>
        Loc.Format("LiveLevelTooltip", string.IsNullOrWhiteSpace(ExecutableName) ? WindowTitle : ExecutableName.Trim());

    partial void OnForegroundVolumeChanged(int? value) => RefreshLiveLevel();

    partial void OnMuteInBackgroundChanged(bool value) => RefreshLiveLevel();

    partial void OnBackgroundVolumeChanged(int value) => RefreshLiveLevel();

    private bool ShowsLiveLevel => MuteInBackground && BackgroundVolume > 0 && ForegroundVolume is null;

    /// <summary>Reads the running game's level in the background while it is shown: Custom volume, and no in-front level stored.</summary>
    public void RefreshLiveLevel()
    {
        if (!ShowsLiveLevel)
        {
            LiveForegroundVolume = null;
            return;
        }

        if (_readLiveLevel is null || _readingLiveLevel)
        {
            return;
        }

        _readingLiveLevel = true;
        var name = ExecutableName;
        _readLiveLevel(RuleId, name).ContinueWith(read => UiDispatch.Post(() =>
        {
            _readingLiveLevel = false;
            if (name != ExecutableName)
            {
                RefreshLiveLevel();
                return;
            }

            LiveForegroundVolume = ShowsLiveLevel && read.IsCompletedSuccessfully ? read.Result : null;
        }), TaskScheduler.Default);
    }

    /// <summary>The engine learned a new background level from the mixer: shown only when there are no unsaved edits.</summary>
    public void ApplyLearnedBackgroundVolume(int percent)
    {
        if (IsDirty)
        {
            return;
        }

        BackgroundVolume = percent;
        _baseline = CaptureState();
    }

    /// <summary>A hotkey or the tray switched something in the saved rule: show it, and keep the other unsaved edits.</summary>
    public void ApplySavedSwitches(ProcessRule rule)
    {
        if (rule.IsEnabled != _baseline.IsEnabled)
        {
            IsEnabled = rule.IsEnabled;
        }

        if (rule.IsBorderless != _baseline.IsBorderless)
        {
            IsBorderless = rule.IsBorderless;
        }

        if (rule.LockCursor != _baseline.LockCursor)
        {
            LockCursor = rule.LockCursor;
        }

        if (rule.MuteInBackground != _baseline.MuteInBackground)
        {
            MuteInBackground = rule.MuteInBackground;
        }

        _baseline = _baseline with
        {
            IsEnabled = rule.IsEnabled,
            IsBorderless = rule.IsBorderless,
            LockCursor = rule.LockCursor,
            MuteInBackground = rule.MuteInBackground
        };
    }

    /// <summary>Follow a profile (its options fill in at once) or, with an empty key, keep the current options as own settings.</summary>
    public void Follow(string key, RuleDefaults? profile)
    {
        Profile = key;
        if (profile is not null)
        {
            ShowOptions(profile);
        }
    }

    /// <summary>A profile this rule follows changed; show its options without making the page dirty.</summary>
    public void ApplyFollowed(ProcessRule rule)
    {
        if (!IsFollowing || rule.Profile != _baseline.Profile)
        {
            return;
        }

        var dirty = IsDirty;
        var opts = new RuleDefaults
        {
            IsBorderless = rule.IsBorderless, IsAlwaysOnTop = rule.IsAlwaysOnTop, IsExpandToScreen = rule.IsExpandToScreen,
            MuteInBackground = rule.MuteInBackground, BackgroundVolume = rule.BackgroundVolume, ForegroundVolume = rule.ForegroundVolume,
            LockCursor = rule.LockCursor, HideCursor = rule.HideCursor, RemoveGameMenus = rule.RemoveGameMenus, HideTaskbar = rule.HideTaskbar,
            LowerOtherApps = rule.LowerOtherApps, Priority = rule.Priority, PowerPlan = rule.PowerPlan,
        };
        ShowOptions(opts);
        if (!dirty)
        {
            _baseline = CaptureState();
        }
    }

    private void ShowOptions(RuleDefaults p)
    {
        IsBorderless = p.IsBorderless;
        IsAlwaysOnTop = p.IsAlwaysOnTop;
        if (!UseCustomDimension)
        {
            IsExpandToScreen = p.IsExpandToScreen;
        }

        MuteInBackground = p.MuteInBackground;
        BackgroundVolume = p.BackgroundVolume;
        ForegroundVolume = p.ForegroundVolume;
        LockCursor = p.LockCursor;
        HideCursor = p.HideCursor;
        RemoveGameMenus = p.RemoveGameMenus;
        HideTaskbar = p.HideTaskbar;
        LowerOtherApps = p.LowerOtherApps;
        Priority = p.Priority;
        PowerPlan = p.PowerPlan;
    }

    partial void OnProfileChanged(string value) => OnPropertyChanged(nameof(IsFollowing));

    public void RefreshFilteredProcesses()
    {
        var filter = ExecutableName?.Trim() ?? string.Empty;
        FilteredProcesses = filter.Length == 0
            ? AllProcesses
            : AllProcesses.Where(p =>
                p.ExecutableName.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || p.WindowTitle.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || p.DisplayText.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public bool TryBuild(out ProcessRule? rule)
    {
        ValidationMessage = null;

        var title = WindowTitle.Trim();
        var exe = ExecutableName.Trim();

        if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(exe))
        {
            ValidationMessage = Loc.Get("ValidationMatchRequired");
            rule = null;
            return false;
        }

        if (TitleMode == TitleMode.Regex && !string.IsNullOrWhiteSpace(title) && !IsValidRegex(title))
        {
            ValidationMessage = Loc.Get("ValidationInvalidRegex");
            rule = null;
            return false;
        }

        rule = new ProcessRule
        {
            Id = RuleId,
            WindowTitle = title,
            TitleMode = TitleMode,
            ExecutableName = exe,
            MatchCondition = MatchCondition,
            IsBorderless = IsBorderless,
            IsAlwaysOnTop = IsAlwaysOnTop,
            IsExpandToScreen = IsExpandToScreen,
            UseCustomDimension = UseCustomDimension,
            CustomX = CustomX,
            CustomY = CustomY,
            CustomWidth = CustomWidth,
            CustomHeight = CustomHeight,
            MuteInBackground = MuteInBackground,
            BackgroundVolume = BackgroundVolume,
            ForegroundVolume = ForegroundVolume,
            LockCursor = LockCursor,
            HideCursor = HideCursor,
            RemoveGameMenus = RemoveGameMenus,
            MonitorId = MonitorId,
            Resolution = Resolution,
            HideTaskbar = HideTaskbar,
            LowerOtherApps = LowerOtherApps,
            Priority = Priority,
            PowerPlan = PowerPlan,
            IsEnabled = IsEnabled,
            Profile = Profile
        };
        return true;
    }

    private static bool IsValidRegex(string pattern)
    {
        try
        {
            _ = new Regex(pattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(150));
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    // Old "And" rules: the same as "Both" once both fields are filled, and the editor asks for both only then.
    private static MatchCondition WithoutAnd(MatchCondition condition) =>
        condition == MatchCondition.And ? MatchCondition.Both : condition;

    partial void OnTitleModeChanged(TitleMode value) =>
        OnPropertyChanged(nameof(WindowTitlePlaceholder));

    partial void OnMatchConditionChanged(MatchCondition value) =>
        OnPropertyChanged(nameof(MatchConditionToolTip));

    partial void OnIsExpandToScreenChanged(bool value)
    {
        if (_syncingExclusive || !value || !UseCustomDimension)
        {
            return;
        }

        _syncingExclusive = true;
        UseCustomDimension = false;
        _syncingExclusive = false;
    }

    partial void OnUseCustomDimensionChanged(bool value)
    {
        if (_syncingExclusive)
        {
            OnPropertyChanged(nameof(CustomDimensionSummary));
            return;
        }

        OnPropertyChanged(nameof(CustomDimensionSummary));

        if (!value)
        {
            return;
        }

        if (IsExpandToScreen)
        {
            _syncingExclusive = true;
            IsExpandToScreen = false;
            _syncingExclusive = false;
        }

        if (!IsDimensionDialogOpen)
        {
            _dimensionDialogFromToggle = true;
            OpenDimensionDialog();
        }
    }

    partial void OnMonitorIdChanged(string value) => OnPropertyChanged(nameof(CustomDimensionSummary));
    partial void OnCustomXChanged(int value) => OnPropertyChanged(nameof(CustomDimensionSummary));
    partial void OnCustomYChanged(int value) => OnPropertyChanged(nameof(CustomDimensionSummary));
    partial void OnCustomWidthChanged(int value) => OnPropertyChanged(nameof(CustomDimensionSummary));
    partial void OnCustomHeightChanged(int value) => OnPropertyChanged(nameof(CustomDimensionSummary));

    [RelayCommand]
    private void OpenDimensionDialog()
    {
        var (screenW, screenH) = ScreenSize();
        DraftX = CustomX;
        DraftY = CustomY;
        DraftWidth = CustomWidth > 0 ? CustomWidth : screenW;
        DraftHeight = CustomHeight > 0 ? CustomHeight : screenH;
        IsDimensionDialogOpen = true;
    }

    [RelayCommand]
    private void EditDimensionDialog()
    {
        _dimensionDialogFromToggle = false;
        OpenDimensionDialog();
    }

    [RelayCommand]
    private void SaveDimensionDialog()
    {
        CustomX = (int)Math.Round(DraftX);
        CustomY = (int)Math.Round(DraftY);
        CustomWidth = Math.Max(0, (int)Math.Round(DraftWidth));
        CustomHeight = Math.Max(0, (int)Math.Round(DraftHeight));
        _dimensionDialogFromToggle = false;
        UseCustomDimension = true;
        IsDimensionDialogOpen = false;
        OnPropertyChanged(nameof(CustomDimensionSummary));
    }

    [RelayCommand]
    private void CancelDimensionDialog()
    {
        IsDimensionDialogOpen = false;
        if (_dimensionDialogFromToggle)
        {
            _dimensionDialogFromToggle = false;
            UseCustomDimension = false;
        }
    }

    private async Task RefreshProcessSnapshotCoreAsync(CancellationToken cancellationToken)
    {
        var version = Interlocked.Increment(ref _refreshVersion);

        IReadOnlyList<ProcessSuggestion> processes;
        try
        {
            processes = await _processCatalog.GetRunningProcessesAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch
        {
            processes = [];
        }

        if (cancellationToken.IsCancellationRequested || version != _refreshVersion)
        {
            return;
        }

        await UiDispatch.InvokeAsync(() =>
        {
            if (version != _refreshVersion)
            {
                return;
            }

            AllProcesses = processes;
            RefreshFilteredProcesses();
        }).ConfigureAwait(false);
    }
}
