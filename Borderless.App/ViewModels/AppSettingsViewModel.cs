using System.ComponentModel;
using System.Diagnostics;
using AwAUI.Platform;
using Borderless.App.Helpers;
using Borderless.App.Localization;
using Borderless.App.Models;
using Borderless.App.Services;
using Borderless.App.Views;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Borderless.App.Native;

namespace Borderless.App.ViewModels;

public sealed partial class AppSettingsViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan SaveDebounce = TimeSpan.FromMilliseconds(450);
    private Task _lastSave = Task.CompletedTask;
    private Task _lastStartup = Task.CompletedTask;

    private readonly SettingsStore _store;
    private readonly StartupRegistrationService _startup;
    private readonly UpdateService _updater;
    private readonly object _saveGate = new();
    private CancellationTokenSource? _saveCts;
    private CancellationTokenSource? _updateCts;
    private bool _suppressSave;
    private bool _disposed;

    [ObservableProperty]
    private bool _defaultIsBorderless = true;

    [ObservableProperty]
    private bool _defaultIsAlwaysOnTop;

    [ObservableProperty]
    private bool _defaultIsExpandToScreen = true;

    [ObservableProperty]
    private bool _defaultMuteInBackground;

    [ObservableProperty]
    private int _defaultBackgroundVolume;

    [ObservableProperty]
    private int? _defaultForegroundVolume;

    [ObservableProperty]
    private bool _defaultLockCursor;

    [ObservableProperty]
    private bool _defaultHideCursor;

    [ObservableProperty]
    private bool _defaultRemoveGameMenus;

    [ObservableProperty]
    private bool _defaultHideTaskbar;

    [ObservableProperty]
    private bool _defaultLowerOtherApps;

    [ObservableProperty]
    private GamePriority _defaultPriority;

    [ObservableProperty]
    private string _defaultPowerPlan = string.Empty;

    [ObservableProperty]
    private bool _defaultIsEnabled = true;

    [ObservableProperty]
    private MatchCondition _defaultMatchCondition = MatchCondition.Both;

    [ObservableProperty]
    private bool _startOnStartup;

    [ObservableProperty]
    private bool _closeToTray;

    [ObservableProperty]
    private bool _gamesAsList;

    [ObservableProperty]
    private bool _startInTray;

    [ObservableProperty]
    private LanguageOption _selectedLanguage = LanguageManager.Options[0];

    [ObservableProperty]
    private bool _updaterEnabled;

    [ObservableProperty]
    private bool _autoUpdateWithoutConfirmation;

    /// <summary>Show modal update dialog when a new version is found (default on).</summary>
    [ObservableProperty]
    private bool _showUpdateDialog = true;

    [ObservableProperty]
    private bool _fadeVolume = true;

    [ObservableProperty]
    private FadeSpeed _fadeSpeed = FadeSpeed.Medium;

    [ObservableProperty]
    private AppTheme _theme;

    /// <summary>Executable names that rules with "Lower other apps" lower.</summary>
    [ObservableProperty]
    private IReadOnlyList<string> _lowerApps = [];

    [ObservableProperty]
    private int _lowerAppsLevel = 30;

    /// <summary>Modes the user kept after a test.</summary>
    [ObservableProperty]
    private IReadOnlyList<TestedMode> _testedModes = [];

    [ObservableProperty]
    private bool _hotkeysEnabled;

    [ObservableProperty]
    private SettingsTab _settingsTab;

    /// <summary>The action whose key box is recording; no hotkey is registered meanwhile, so all can be recorded.</summary>
    [ObservableProperty]
    private HotkeyAction? _recordingHotkey;

    // By HotkeyAction; null = not set.
    private readonly GlobalHotKeyGesture?[] _hotkeys;

    /// <summary>Actions whose combination Windows refused because another program has it.</summary>
    public HashSet<HotkeyAction> RefusedHotkeys { get; set; } = [];

    [ObservableProperty]
    private bool _isCheckingForUpdates;

    [ObservableProperty]
    private string _updateStatusMessage = string.Empty;

    [ObservableProperty]
    private bool _showUpdateHint;

    [ObservableProperty]
    private string _updateHintLabel = string.Empty;

    [ObservableProperty]
    private string _updateHintToolTip = string.Empty;

    private UpdateCheckResult? _pendingUpdate;

    public string AppVersionText =>
        string.Format(Loc.Get("AboutVersionFormat"), AppMetadata.GetLocalVersionString());

    public string AppAuthorText =>
        string.Format(Loc.Get("AboutAuthorFormat"), AppMetadata.Author);

    public string RepositoryUrl => AppMetadata.RepositoryUrl;

    public IReadOnlyList<LanguageOption> LanguageOptions => LanguageManager.Options;

    public IReadOnlyList<MatchConditionOption> MatchConditionOptions { get; private set; } =
        MatchConditionOption.CreateAll();

    public string DefaultMatchConditionToolTip =>
        MatchConditionOption.Find(MatchConditionOptions, DefaultMatchCondition).FormattedToolTip;

    public AppSettingsViewModel(
        SettingsStore store,
        StartupRegistrationService startup,
        UpdateService updater)
    {
        _store = store;
        _startup = startup;
        _updater = updater;

        _suppressSave = true;
        var settings = store.Load();
        _profiles = settings.Profiles is { Count: > 0 } saved ? saved.DistinctBy(p => p.Id).ToList() : [settings.Defaults];
        ActiveProfileId = _profiles.Any(p => p.Id == settings.ActiveProfile) ? settings.ActiveProfile : _profiles[0].Id;
        ProfilesOffered = settings.ProfilesOffered;
        EditedProfile = _profiles.IndexOf(ActiveProfile);
        ShowProfile(ActiveProfile);
        StartOnStartup = settings.StartOnStartup;
        CloseToTray = settings.CloseToTray;
        GamesAsList = settings.GamesAsList;
        StartInTray = settings.StartInTray;
        SelectedLanguage = LanguageManager.FindOption(settings.UiLanguage);
        UpdaterEnabled = settings.UpdaterEnabled;
        // Store installs always go through Store UI — silent auto-update is GitHub/Inno only.
        AutoUpdateWithoutConfirmation = AppDistribution.UsesGitHubUpdates
            && settings.AutoUpdateWithoutConfirmation;
        ShowUpdateDialog = settings.ShowUpdateDialog ?? true;
        FadeVolume = settings.FadeVolume;
        FadeSpeed = settings.FadeSpeed;
        Theme = Enum.IsDefined(settings.Theme) ? settings.Theme : AppTheme.System;
        LowerApps = settings.LowerApps ?? [];
        LowerAppsLevel = Math.Clamp(settings.LowerAppsLevel, 5, 100);
        TestedModes = settings.TestedModes?.Where(t => t is { MonitorId: not null, Mode: not null }).ToList() ?? [];
        HotkeysEnabled = settings.HotkeysEnabled;
        SettingsTab = AppSettings.ParseTab(settings.SettingsTab);
        _hotkeys =
        [
            HotkeyText.Parse(settings.HotkeyAddRule),
            HotkeyText.Parse(settings.HotkeyBorderless),
            HotkeyText.Parse(settings.HotkeyCursorLock),
            HotkeyText.Parse(settings.HotkeyGameVolume),
            HotkeyText.Parse(settings.HotkeyNextProfile)
        ];
        _suppressSave = false;

        // Without the saved choice, the startup task stays as it is.
        if (_store.UnreadablePath is null)
        {
            ApplyStartup(StartOnStartup);
        }

        UpdateStatusMessage = Loc.Get("UpdateStatusIdle");
        Loc.Source.PropertyChanged += OnLocChanged;
    }

    public bool AllowsUpdates => AppDistribution.AllowsUpdates;

    /// <summary>Silent auto-install without confirmation (GitHub/Inno only).</summary>
    public bool IsAutoUpdateSettingEnabled =>
        AllowsUpdates && UpdaterEnabled && AppDistribution.UsesGitHubUpdates;

    /// <summary>Muted hint under auto-update when Store channel disables it.</summary>
    public string AutoUpdateDisabledHint =>
        AppDistribution.UsesStoreUpdates
            ? Loc.Get("SettingsAutoUpdateStoreDisabledHint")
            : string.Empty;

    /// <summary>What a new rule starts with: the active profile.</summary>
    public RuleDefaults CreateRuleDefaults()
    {
        StoreEdited();
        return ActiveProfile.Clone();
    }

    /// <summary>What "Lower other apps" does now, shown under that switch.</summary>
    public string LowerOtherAppsText => LowerApps.Count == 0
        ? Loc.Get("LowerOtherAppsEmpty")
        : Loc.Format("LowerOtherAppsHint", string.Join(", ", LowerApps), LowerAppsLevel);

    private List<RuleDefaults> _profiles;

    public IReadOnlyList<RuleDefaults> Profiles => _profiles;

    /// <summary>The profile tab shown on the Profiles page; the Default* properties edit it.</summary>
    [ObservableProperty]
    private int _editedProfile;

    [ObservableProperty]
    private Guid _activeProfileId;

    public bool ProfilesOffered { get; set; }

    /// <summary>A profile's options, the list or the active profile changed; following rules must copy again.</summary>
    public event Action? ProfilesChanged;

    /// <summary>A profile was deleted; its rules move to the first profile.</summary>
    public event Action<Guid>? ProfileRemoved;

    public void MarkProfilesOffered()
    {
        ProfilesOffered = true;
        ScheduleSave();
    }

    public RuleDefaults ActiveProfile => _profiles.FirstOrDefault(p => p.Id == ActiveProfileId) ?? _profiles[0];

    /// <summary>The profile a rule follows; null for own settings.</summary>
    public RuleDefaults? ProfileFor(ProcessRule rule) => rule.Profile switch
    {
        "" => null,
        ProcessRule.ActiveProfileKey => ActiveProfile,
        // An id from another PC (imported rule) keeps the rule's own options.
        var id => _profiles.FirstOrDefault(p => p.Id.ToString() == id),
    };

    public static string ProfileName(RuleDefaults profile) =>
        profile.Name.Length == 0 ? Loc.Get("ProfileDefault") : profile.Name;

    public void SelectProfile(int index)
    {
        if (index < 0 || index >= _profiles.Count || index == EditedProfile)
        {
            return;
        }

        StoreEdited();
        EditedProfile = index;
        ShowProfile(_profiles[index]);
    }

    /// <summary>A new profile, a copy of <paramref name="from"/> or of the first one.</summary>
    public void AddProfile(RuleDefaults? from = null)
    {
        StoreEdited();
        var copy = (from ?? _profiles[0]).Clone();
        copy.Id = Guid.NewGuid();
        copy.Name = from is null
            ? Loc.Format("ProfileNewName", _profiles.Count + 1)
            : Loc.Format("ProfileCopyName", ProfileName(from));
        _profiles.Add(copy);
        EditedProfile = _profiles.Count - 1;
        ShowProfile(copy);
        OnPropertyChanged(nameof(Profiles));
        ScheduleSave();
    }

    public void RenameProfile(int index, string name)
    {
        name = name.Trim();
        if (index < 0 || index >= _profiles.Count || name.Length == 0)
        {
            return;
        }

        // The first profile keeps its translated name until it gets a real one.
        _profiles[index].Name = index == 0 && name == Loc.Get("ProfileDefault") ? string.Empty : name;
        OnPropertyChanged(nameof(Profiles));
        ScheduleSave();
    }

    /// <summary>The first profile stays; rules of a deleted one follow the first.</summary>
    public void DeleteProfile(int index)
    {
        if (index <= 0 || index >= _profiles.Count)
        {
            return;
        }

        StoreEdited();
        var gone = _profiles[index];
        _profiles.RemoveAt(index);
        if (ActiveProfileId == gone.Id)
        {
            _suppressSave = true;
            ActiveProfileId = _profiles[0].Id;
            _suppressSave = false;
        }

        EditedProfile = 0;
        ShowProfile(_profiles[0]);
        OnPropertyChanged(nameof(Profiles));
        ProfileRemoved?.Invoke(gone.Id);
        ProfilesChanged?.Invoke();
        ScheduleSave();
    }

    /// <summary>Makes the next profile active and returns it.</summary>
    public RuleDefaults NextProfile()
    {
        var next = _profiles[(_profiles.IndexOf(ActiveProfile) + 1) % _profiles.Count];
        ActiveProfileId = next.Id;
        return next;
    }

    /// <summary>Flips one hotkey option in a profile; returns the new state.</summary>
    public bool ToggleProfileOption(RuleDefaults profile, HotkeyAction action)
    {
        StoreEdited();
        var on = action switch
        {
            HotkeyAction.Borderless => profile.IsBorderless = !profile.IsBorderless,
            HotkeyAction.CursorLock => profile.LockCursor = !profile.LockCursor,
            _ => profile.MuteInBackground = !profile.MuteInBackground,
        };
        if (_profiles.IndexOf(profile) == EditedProfile)
        {
            ShowProfile(profile);
        }

        ProfilesChanged?.Invoke();
        ScheduleSave();
        return on;
    }

    partial void OnActiveProfileIdChanged(Guid value)
    {
        if (_suppressSave)
        {
            return;
        }

        ProfilesChanged?.Invoke();
        ScheduleSave();
    }

    private void ProfileEdited()
    {
        if (_suppressSave)
        {
            return;
        }

        StoreEdited();
        ProfilesChanged?.Invoke();
        ScheduleSave();
    }

    private void ShowProfile(RuleDefaults p)
    {
        var suppressed = _suppressSave;
        _suppressSave = true;
        DefaultIsBorderless = p.IsBorderless;
        DefaultIsAlwaysOnTop = p.IsAlwaysOnTop;
        DefaultIsExpandToScreen = p.IsExpandToScreen;
        DefaultMuteInBackground = p.MuteInBackground;
        DefaultBackgroundVolume = p.BackgroundVolume;
        DefaultForegroundVolume = p.ForegroundVolume;
        DefaultLockCursor = p.LockCursor;
        DefaultHideCursor = p.HideCursor;
        DefaultRemoveGameMenus = p.RemoveGameMenus;
        DefaultHideTaskbar = p.HideTaskbar;
        DefaultLowerOtherApps = p.LowerOtherApps;
        DefaultPriority = p.Priority;
        DefaultPowerPlan = p.PowerPlan ?? string.Empty;
        DefaultIsEnabled = p.IsEnabled;
        DefaultMatchCondition = p.MatchCondition;
        _suppressSave = suppressed;
    }

    private void StoreEdited()
    {
        var p = _profiles[EditedProfile];
        p.IsBorderless = DefaultIsBorderless;
        p.IsAlwaysOnTop = DefaultIsAlwaysOnTop;
        p.IsExpandToScreen = DefaultIsExpandToScreen;
        p.MuteInBackground = DefaultMuteInBackground;
        p.BackgroundVolume = DefaultBackgroundVolume;
        p.ForegroundVolume = DefaultForegroundVolume;
        p.LockCursor = DefaultLockCursor;
        p.HideCursor = DefaultHideCursor;
        p.RemoveGameMenus = DefaultRemoveGameMenus;
        p.HideTaskbar = DefaultHideTaskbar;
        p.LowerOtherApps = DefaultLowerOtherApps;
        p.Priority = DefaultPriority;
        p.PowerPlan = DefaultPowerPlan;
        p.IsEnabled = DefaultIsEnabled;
        p.MatchCondition = DefaultMatchCondition;
    }

    public GlobalHotKeyGesture? GetHotkey(HotkeyAction action) => _hotkeys[(int)action];

    /// <summary>The other action that already uses these keys, if any.</summary>
    public HotkeyAction? FindHotkeyOwner(HotkeyAction action, GlobalHotKeyGesture keys) =>
        Enum.GetValues<HotkeyAction>().Where(a => a != action && GetHotkey(a) == keys).Select(a => (HotkeyAction?)a).FirstOrDefault();

    /// <summary>Takes effect when recording ends.</summary>
    public void SetHotkey(HotkeyAction action, GlobalHotKeyGesture? keys)
    {
        _hotkeys[(int)action] = keys;
        ScheduleSave();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Loc.Source.PropertyChanged -= OnLocChanged;
        FlushSave();
        _saveCts?.Dispose();
        _updateCts?.Cancel();
        _updateCts?.Dispose();
        _updater.Dispose();
    }

    private void OnLocChanged(object? sender, PropertyChangedEventArgs e)
    {
        MatchConditionOptions = MatchConditionOption.CreateAll();
        OnPropertyChanged(nameof(MatchConditionOptions));
        OnPropertyChanged(nameof(DefaultMatchConditionToolTip));
        OnPropertyChanged(nameof(AppVersionText));
        OnPropertyChanged(nameof(AppAuthorText));
        OnPropertyChanged(nameof(AutoUpdateDisabledHint));
        RefreshUpdateHintTexts();
        if (!IsCheckingForUpdates)
        {
            UpdateStatusMessage = Loc.Get("UpdateStatusIdle");
        }
    }

    /// <summary>Writes pending settings immediately (e.g. app exit).</summary>
    public void FlushSave()
    {
        CancellationTokenSource? pending;
        lock (_saveGate)
        {
            pending = _saveCts;
            _saveCts = null;
        }

        pending?.Cancel();
        pending?.Dispose();
        SaveNow();
        _lastSave.Wait(TimeSpan.FromSeconds(5));
    }

    public void LaunchPendingUpdateInstaller()
    {
        if (_disposed || !AllowsUpdates)
        {
            return;
        }

        _updater.TryLaunchPendingInstaller();
    }

    public Task CheckForUpdatesOnStartupAsync()
    {
        if (!AllowsUpdates || !UpdaterEnabled)
        {
            return Task.CompletedTask;
        }

        return RunUpdateCheckAsync(interactive: false);
    }

    [RelayCommand]
    private Task CheckForUpdatesAsync() => RunUpdateCheckAsync(interactive: true);

    /// <summary>Opens the update dialog for a previously detected pending update.</summary>
    public Task ShowPendingUpdateDialogAsync()
    {
        if (!AllowsUpdates || _pendingUpdate is null || !_pendingUpdate.IsUpdateAvailable)
        {
            return Task.CompletedTask;
        }

        return PromptAndHandleUpdateAsync(_pendingUpdate, CancellationToken.None);
    }

    [RelayCommand]
    private Task OpenPendingUpdateDialogAsync() => ShowPendingUpdateDialogAsync();

    [RelayCommand]
    private void OpenRepository()
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = RepositoryUrl,
            UseShellExecute = true
        });
    }

    private async Task RunUpdateCheckAsync(bool interactive)
    {
        if (_disposed || !AllowsUpdates || IsCheckingForUpdates)
        {
            return;
        }

        _updateCts?.Cancel();
        _updateCts?.Dispose();
        _updateCts = new CancellationTokenSource();
        var token = _updateCts.Token;

        await UiDispatch.InvokeAsync(() =>
        {
            IsCheckingForUpdates = true;
            UpdateStatusMessage = Loc.Get("UpdateChecking");
        }).ConfigureAwait(false);

        UpdateCheckResult result;
        try
        {
            result = await _updater.CheckForUpdatesAsync(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            await UiDispatch.InvokeAsync(() =>
            {
                IsCheckingForUpdates = false;
                UpdateStatusMessage = Loc.Get("UpdateStatusIdle");
            }).ConfigureAwait(false);
            return;
        }

        await UiDispatch.InvokeAsync(() =>
        {
            IsCheckingForUpdates = false;
            UpdateStatusMessage = result.ErrorMessage
                ?? result.StatusMessage
                ?? Loc.Get("UpdateStatusIdle");
        }).ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(result.ErrorMessage) || !result.IsUpdateAvailable)
        {
            await UiDispatch.InvokeAsync(ClearPendingUpdate).ConfigureAwait(false);

            if (interactive && !string.IsNullOrWhiteSpace(result.ErrorMessage))
            {
                await UiDispatch.InvokeAsync(() =>
                    MessageDialog.Warning(result.ErrorMessage, AppMetadata.Product)).ConfigureAwait(false);
            }

            return;
        }

        await UiDispatch.InvokeAsync(() => SetPendingUpdate(result)).ConfigureAwait(false);

        if (AutoUpdateWithoutConfirmation)
        {
            await HandleUpdatePromptAsync(result, UpdatePromptResult.DownloadNow, token).ConfigureAwait(false);
            return;
        }

        // Interactive check always opens the dialog; startup/background respects the setting.
        if (!interactive && !ShowUpdateDialog)
        {
            return;
        }

        await PromptAndHandleUpdateAsync(result, token).ConfigureAwait(false);
    }

    private async Task PromptAndHandleUpdateAsync(UpdateCheckResult result, CancellationToken cancellationToken)
    {
        var promptResult = await UiDispatch.InvokeAsync(() => UpdateAvailableDialog.ShowAsync(result))
            .Unwrap()
            .ConfigureAwait(false);

        await HandleUpdatePromptAsync(result, promptResult, cancellationToken).ConfigureAwait(false);
    }

    private async Task HandleUpdatePromptAsync(
        UpdateCheckResult result,
        UpdatePromptResult promptResult,
        CancellationToken token)
    {
        if (promptResult == UpdatePromptResult.Cancel)
        {
            return;
        }

        try
        {
            await UiDispatch.InvokeAsync(() =>
                UpdateStatusMessage = Loc.Get("UpdateDownloading")).ConfigureAwait(false);

            if (AppDistribution.UsesStoreUpdates)
            {
                await UiDispatch.InvokeAsync(ClearPendingUpdate).ConfigureAwait(false);
                await _updater.ApplyUpdateAsync(result, token).ConfigureAwait(false);
                return;
            }

            if (promptResult == UpdatePromptResult.DownloadNow)
            {
                await UiDispatch.InvokeAsync(ClearPendingUpdate).ConfigureAwait(false);
                await _updater.ApplyUpdateAsync(result, token).ConfigureAwait(false);
                return;
            }

            var path = await _updater.DownloadUpdateAsync(result, token).ConfigureAwait(false);
            _updater.ScheduleInstallOnExit(path);
            await UiDispatch.InvokeAsync(() =>
            {
                ClearPendingUpdate();
                UpdateStatusMessage = Loc.Get("UpdateQueuedForExit");
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await UiDispatch.InvokeAsync(() =>
            {
                UpdateStatusMessage = string.Format(Loc.Get("UpdateApplyErrorFormat"), ex.Message);
                MessageDialog.Error(UpdateStatusMessage, AppMetadata.Product);
            }).ConfigureAwait(false);
        }
    }

    private void SetPendingUpdate(UpdateCheckResult result)
    {
        _pendingUpdate = result;
        ShowUpdateHint = true;
        RefreshUpdateHintTexts();
    }

    private void ClearPendingUpdate()
    {
        _pendingUpdate = null;
        ShowUpdateHint = false;
        UpdateHintLabel = string.Empty;
        UpdateHintToolTip = string.Empty;
    }

    private void RefreshUpdateHintTexts()
    {
        if (_pendingUpdate?.RemoteVersion is null)
        {
            return;
        }

        var remote = _pendingUpdate.RemoteVersion.ToString();
        var local = _pendingUpdate.LocalVersion.ToString();
        UpdateHintLabel = string.Format(Loc.Get("UpdateHintLabelFormat"), remote);
        UpdateHintToolTip = string.Format(Loc.Get("UpdateAvailableFormat"), remote, local);
    }

    partial void OnDefaultIsBorderlessChanged(bool value) => ProfileEdited();
    partial void OnDefaultIsAlwaysOnTopChanged(bool value) => ProfileEdited();
    partial void OnDefaultIsExpandToScreenChanged(bool value) => ProfileEdited();
    partial void OnDefaultMuteInBackgroundChanged(bool value) => ProfileEdited();
    partial void OnDefaultBackgroundVolumeChanged(int value) => ProfileEdited();
    partial void OnDefaultForegroundVolumeChanged(int? value) => ProfileEdited();
    partial void OnDefaultLockCursorChanged(bool value) => ProfileEdited();
    partial void OnDefaultHideCursorChanged(bool value) => ProfileEdited();
    partial void OnDefaultRemoveGameMenusChanged(bool value) => ProfileEdited();
    partial void OnDefaultHideTaskbarChanged(bool value) => ProfileEdited();
    partial void OnDefaultLowerOtherAppsChanged(bool value) => ProfileEdited();
    partial void OnDefaultPriorityChanged(GamePriority value) => ProfileEdited();
    partial void OnDefaultPowerPlanChanged(string value) => ProfileEdited();
    partial void OnDefaultIsEnabledChanged(bool value) => ProfileEdited();

    partial void OnDefaultMatchConditionChanged(MatchCondition value)
    {
        OnPropertyChanged(nameof(DefaultMatchConditionToolTip));
        ProfileEdited();
    }

    partial void OnStartOnStartupChanged(bool value)
    {
        ScheduleSave();
        ApplyStartup(value);
    }

    // One after the other, so quick clicks end at the last one.
    private void ApplyStartup(bool enabled) => _lastStartup = _lastStartup.ContinueWith(_ =>
    {
        try
        {
            _startup.Apply(enabled);
        }
        catch (Exception ex) when (enabled)
        {
            UiDispatch.Post(() =>
            {
                StartOnStartup = false;
                MessageDialog.Error(Loc.Format("StartupFailed", ex.Message), AppMetadata.Product);
            });
        }
        catch
        {
            // Nothing to switch off.
        }
    }, TaskScheduler.Default);

    partial void OnCloseToTrayChanged(bool value) => ScheduleSave();

    partial void OnGamesAsListChanged(bool value) => ScheduleSave();

    partial void OnStartInTrayChanged(bool value) => ScheduleSave();

    partial void OnSelectedLanguageChanged(LanguageOption value)
    {
        if (value is null)
        {
            return;
        }

        LanguageManager.Apply(value.Code);
        ScheduleSave();
    }

    partial void OnUpdaterEnabledChanged(bool value)
    {
        if (!value && AutoUpdateWithoutConfirmation)
        {
            _suppressSave = true;
            AutoUpdateWithoutConfirmation = false;
            _suppressSave = false;
        }

        if (!value)
        {
            ClearPendingUpdate();
        }

        OnPropertyChanged(nameof(IsAutoUpdateSettingEnabled));
        ScheduleSave();
    }

    partial void OnAutoUpdateWithoutConfirmationChanged(bool value)
    {
        if (value && AppDistribution.UsesStoreUpdates)
        {
            _suppressSave = true;
            AutoUpdateWithoutConfirmation = false;
            _suppressSave = false;
            return;
        }

        ScheduleSave();
    }
    partial void OnShowUpdateDialogChanged(bool value) => ScheduleSave();
    partial void OnFadeVolumeChanged(bool value) => ScheduleSave();
    partial void OnFadeSpeedChanged(FadeSpeed value) => ScheduleSave();
    partial void OnThemeChanged(AppTheme value) => ScheduleSave();
    partial void OnLowerAppsChanged(IReadOnlyList<string> value) => ScheduleSave();
    partial void OnLowerAppsLevelChanged(int value) => ScheduleSave();
    partial void OnTestedModesChanged(IReadOnlyList<TestedMode> value) => ScheduleSave();
    partial void OnHotkeysEnabledChanged(bool value) => ScheduleSave();
    partial void OnSettingsTabChanged(SettingsTab value) => ScheduleSave();

    private void ScheduleSave()
    {
        if (_suppressSave || _disposed)
        {
            return;
        }

        CancellationTokenSource cts;
        lock (_saveGate)
        {
            _saveCts?.Cancel();
            _saveCts?.Dispose();
            _saveCts = new CancellationTokenSource();
            cts = _saveCts;
        }

        var token = cts.Token;
        _ = DebouncedSaveAsync(token);
    }

    private async Task DebouncedSaveAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(SaveDebounce, token).ConfigureAwait(false);
            if (token.IsCancellationRequested)
            {
                return;
            }

            SaveNow();
        }
        catch (OperationCanceledException)
        {
            // Newer change restarted the debounce window.
        }
    }

    private void SaveNow()
    {
        if (_suppressSave)
        {
            return;
        }

        var snapshot = ToModel();
        // Chained so saves land in order; FlushSave waits on the tail.
        _lastSave = _lastSave.ContinueWith(_ =>
        {
            try
            {
                _store.Save(snapshot);
            }
            catch
            {
                // Ignore transient IO failures; next change will retry.
            }
        }, TaskScheduler.Default);
    }

    private AppSettings ToModel() => new()
    {
        Defaults = CreateRuleDefaults(),
        Profiles = [.. _profiles.Select(p => p.Clone())],
        ActiveProfile = ActiveProfileId,
        ProfilesOffered = ProfilesOffered,
        StartOnStartup = StartOnStartup,
        CloseToTray = CloseToTray,
        GamesAsList = GamesAsList,
        StartInTray = StartInTray,
        UiLanguage = SelectedLanguage?.Code ?? LanguageManager.SystemCode,
        UpdaterEnabled = UpdaterEnabled,
        AutoUpdateWithoutConfirmation = AutoUpdateWithoutConfirmation,
        ShowUpdateDialog = ShowUpdateDialog,
        FadeVolume = FadeVolume,
        FadeSpeed = FadeSpeed,
        Theme = Theme,
        LowerApps = [.. LowerApps],
        LowerAppsLevel = LowerAppsLevel,
        TestedModes = [.. TestedModes],
        HotkeysEnabled = HotkeysEnabled,
        HotkeyAddRule = HotkeyText.Format(GetHotkey(HotkeyAction.AddRule)),
        HotkeyBorderless = HotkeyText.Format(GetHotkey(HotkeyAction.Borderless)),
        HotkeyCursorLock = HotkeyText.Format(GetHotkey(HotkeyAction.CursorLock)),
        HotkeyGameVolume = HotkeyText.Format(GetHotkey(HotkeyAction.GameVolume)),
        HotkeyNextProfile = HotkeyText.Format(GetHotkey(HotkeyAction.NextProfile)),
        SettingsTab = SettingsTab.ToString()
    };
}
