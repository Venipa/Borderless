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
    private readonly Func<Guid, string, int?>? _readLiveLevel;
    private RuleEditState _baseline;
    private CancellationTokenSource? _refreshCts;
    private int _refreshVersion;
    private bool _dimensionDialogFromToggle;
    private bool _syncingExclusive;

    public Guid RuleId { get; }

    [ObservableProperty]
    private string _windowTitle = string.Empty;

    [ObservableProperty]
    private bool _useTitleRegex;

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

    [ObservableProperty]
    private string? _validationMessage;

    [ObservableProperty]
    private bool _isLoadingProcesses;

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

    public ObservableCollection<ProcessSuggestion> AllProcesses { get; } = [];

    public ObservableCollection<ProcessSuggestion> FilteredProcesses { get; } = [];

    public IReadOnlyList<MatchConditionOption> MatchConditionOptions { get; } = MatchConditionOption.CreateAll();

    [ObservableProperty]
    private bool _isProcessPickerOpen;

    public string DialogTitle { get; }

    public string EnabledToggleLabel =>
        IsEnabled ? Loc.Get("ToggleRuleEnabled") : Loc.Get("RuleStatusDisabled");

    public string WindowTitlePlaceholder =>
        UseTitleRegex ? Loc.Get("WindowTitlePlaceholderRegex") : Loc.Get("WindowTitlePlaceholder");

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

    public RuleEditorViewModel(ProcessCatalogService processCatalog, RuleDefaults defaults, Func<Guid, string, int?>? readLiveLevel = null)
    {
        _processCatalog = processCatalog;
        _readLiveLevel = readLiveLevel;
        RuleId = Guid.NewGuid();
        DialogTitle = Loc.Get("AddRuleTitle");
        MatchCondition = defaults.MatchCondition;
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
        CustomX = defaults.CustomX;
        CustomY = defaults.CustomY;
        CustomWidth = defaults.CustomWidth;
        CustomHeight = defaults.CustomHeight;
        ApplyExclusiveSizeMode(defaults.UseCustomDimension, defaults.IsExpandToScreen);
        _baseline = CaptureState();
        RefreshLiveLevel();
    }

    public RuleEditorViewModel(ProcessCatalogService processCatalog, ProcessRule rule, Func<Guid, string, int?>? readLiveLevel = null)
    {
        _processCatalog = processCatalog;
        _readLiveLevel = readLiveLevel;
        RuleId = rule.Id;
        WindowTitle = rule.WindowTitle;
        UseTitleRegex = rule.UseTitleRegex;
        ExecutableName = rule.ExecutableName;
        MatchCondition = rule.MatchCondition;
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

    public void SelectProcess(ProcessSuggestion suggestion)
    {
        WindowTitle = suggestion.WindowTitle ?? string.Empty;
        ExecutableName = suggestion.ExecutableName ?? string.Empty;
        IsProcessPickerOpen = false;
        RefreshFilteredProcesses();
    }

    public void OpenProcessPicker()
    {
        RefreshFilteredProcesses();
        IsProcessPickerOpen = FilteredProcesses.Count > 0;
    }

    public void CloseProcessPicker()
    {
        IsProcessPickerOpen = false;
    }

    public bool IsDirty => CaptureState() != _baseline;

    private RuleEditState CaptureState() => new(
        WindowTitle,
        UseTitleRegex,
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
        IsEnabled);

    private readonly record struct RuleEditState(
        string WindowTitle,
        bool UseTitleRegex,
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
        bool IsEnabled);

    partial void OnExecutableNameChanged(string value)
    {
        RefreshFilteredProcesses();
        RefreshLiveLevel();
    }

    /// <summary>The game this rule targets, named in the live dot's tooltip.</summary>
    public string LiveLevelTooltip =>
        Loc.Format("LiveLevelTooltip", string.IsNullOrWhiteSpace(ExecutableName) ? WindowTitle : ExecutableName.Trim());

    /// <summary>Reads the running game's level while no in-front level is stored.</summary>
    partial void OnForegroundVolumeChanged(int? value) => RefreshLiveLevel();

    public void RefreshLiveLevel() =>
        LiveForegroundVolume = ForegroundVolume is null ? _readLiveLevel?.Invoke(RuleId, ExecutableName) : null;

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

    public void RefreshFilteredProcesses()
    {
        var filter = ExecutableName?.Trim() ?? string.Empty;
        IEnumerable<ProcessSuggestion> query = AllProcesses;
        if (!string.IsNullOrEmpty(filter))
        {
            query = AllProcesses.Where(p =>
                p.ExecutableName.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || p.WindowTitle.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || p.DisplayText.Contains(filter, StringComparison.OrdinalIgnoreCase));
        }

        var matches = query.Take(80).ToList();
        FilteredProcesses.Clear();
        foreach (var match in matches)
        {
            FilteredProcesses.Add(match);
        }

        if (IsProcessPickerOpen && FilteredProcesses.Count == 0)
        {
            IsProcessPickerOpen = false;
        }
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

        if (MatchCondition == MatchCondition.And
            && (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(exe)))
        {
            ValidationMessage = Loc.Get("ValidationAndRequiresBoth");
            rule = null;
            return false;
        }

        if (UseTitleRegex && !string.IsNullOrWhiteSpace(title) && !IsValidRegex(title))
        {
            ValidationMessage = Loc.Get("ValidationInvalidRegex");
            rule = null;
            return false;
        }

        rule = new ProcessRule
        {
            Id = RuleId,
            WindowTitle = title,
            UseTitleRegex = UseTitleRegex,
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
            IsEnabled = IsEnabled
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

    partial void OnIsEnabledChanged(bool value) =>
        OnPropertyChanged(nameof(EnabledToggleLabel));

    partial void OnUseTitleRegexChanged(bool value) =>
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

        await UiDispatch.InvokeAsync(() => IsLoadingProcesses = true)
            .ConfigureAwait(false);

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

            AllProcesses.Clear();
            foreach (var process in processes)
            {
                AllProcesses.Add(process);
            }

            RefreshFilteredProcesses();
            if (IsProcessPickerOpen)
            {
                IsProcessPickerOpen = FilteredProcesses.Count > 0;
            }

            IsLoadingProcesses = false;
        }).ConfigureAwait(false);
    }
}
