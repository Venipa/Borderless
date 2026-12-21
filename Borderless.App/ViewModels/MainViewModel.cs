using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Borderless.App.Helpers;
using Borderless.App.Localization;
using Borderless.App.Models;
using Borderless.App.Native;
using Borderless.App.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Borderless.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly RuleStore _ruleStore;
    private readonly RuleEngineService _ruleEngine;
    private readonly ProcessCatalogService _processCatalog;
    // Saves run in order (a newer snapshot never gets overwritten by an older one) and can be awaited on exit.
    private Task _lastSave = Task.CompletedTask;
    // Not on disk yet because the last save failed.
    private List<ProcessRule>? _unsavedRules;

    public ObservableCollection<ProcessRule> Rules { get; } = [];

    public IEnumerable<ProcessRule> FilteredRules => Rules.Where(MatchesRulesSearch);

    public AppSettingsViewModel Settings { get; }

    public DisplayModeService DisplayModes => _ruleEngine.DisplayModes;

    [ObservableProperty]
    private bool _hasRules;

    [ObservableProperty]
    private bool _hasVisibleRules;

    [ObservableProperty]
    private string _rulesSearchText = string.Empty;

    [ObservableProperty]
    private RuleEditorViewModel? _editor;

    /// <summary>All rules paused from the tray; never saved, so a restart resumes.</summary>
    [ObservableProperty]
    private bool _isPaused;

    /// <summary>A rule was added, changed, switched or deleted.</summary>
    public event Action? RulesSaved;

    /// <summary>The yes/no question the shell shows over everything (discard changes, delete a rule).</summary>
    [ObservableProperty]
    private PendingConfirm? _prompt;

    // Page history for back/forward: a section, a saved rule's page, or the add page.
    private readonly record struct NavEntry(AppSection Section, Guid? RuleId, bool IsAdd);

    private static readonly NavEntry ListEntry = new(AppSection.Rules, null, false);
    private static readonly NavEntry AddEntry = new(AppSection.Rules, null, true);
    private readonly Stack<NavEntry> _back = new();
    private readonly Stack<NavEntry> _forward = new();

    public bool IsEditorOpen => Editor is not null;

    [ObservableProperty]
    private AppSection _currentSection = AppSection.Rules;

    public bool IsRulesSection => CurrentSection == AppSection.Rules;
    public bool ShowAddButton => IsRulesSection && !IsEditorOpen;
    public bool ShowRulesEmpty => !HasRules;
    public bool ShowSearchEmpty => HasRules && !HasVisibleRules;

    public MainViewModel(
        RuleStore ruleStore,
        RuleEngineService ruleEngine,
        ProcessCatalogService processCatalog,
        AppSettingsViewModel settings)
    {
        _ruleStore = ruleStore;
        _ruleEngine = ruleEngine;
        _processCatalog = processCatalog;
        Settings = settings;

        Rules.CollectionChanged += OnRulesCollectionChanged;
        _ruleEngine.RuleStatusesChanged += OnRuleStatusesChanged;
        _ruleEngine.BackgroundVolumeLearned += OnBackgroundVolumeLearned;

        foreach (var rule in _ruleStore.Load())
        {
            Rules.Add(rule);
        }

        Settings.ProfilesChanged += SyncFollowers;
        Settings.ProfileRemoved += MoveToFirstProfile;
        SyncFollowers();
        OfferProfiles();

        RefreshRuleVisibility();
        PushRulesToEngine();
        _ruleEngine.Start();
    }

    /// <summary>Copies each profile's options into the rules that follow it.</summary>
    private void SyncFollowers()
    {
        var changed = false;
        foreach (var rule in Rules)
        {
            if (Settings.ProfileFor(rule) is { } profile && !profile.SameOptions(rule))
            {
                profile.CopyTo(rule);
                changed = true;
                if (Editor?.RuleId == rule.Id)
                {
                    Editor.ApplyFollowed(rule);
                }
            }
        }

        if (changed)
        {
            PersistAsync();
            _ruleEngine.ApplyNow();
        }

        UiRefresh.Request();
    }

    private void MoveToFirstProfile(Guid gone)
    {
        var first = Settings.Profiles[0].Id.ToString();
        var moved = Rules.Where(r => r.Profile == gone.ToString()).ToList();
        foreach (var rule in moved)
        {
            rule.Profile = first;
        }

        if (moved.Count > 0)
        {
            PersistAsync();
        }

        if (Editor is { } editor && editor.Profile == gone.ToString())
        {
            editor.Profile = first;
        }
    }

    public int FollowerCount(RuleDefaults profile) => Rules.Count(r => Settings.ProfileFor(r) == profile);

    /// <summary>"Chill profile · 4 games".</summary>
    public string ProfileGamesText(RuleDefaults profile)
    {
        var count = FollowerCount(profile);
        return Loc.Format(count == 1 ? "ProfileGamesOne" : "ProfileGames", AppSettingsViewModel.ProfileName(profile), count);
    }

    // Once, after the update that brought profiles: rules that match the defaults may follow the active profile.
    private void OfferProfiles()
    {
        if (Settings.ProfilesOffered)
        {
            return;
        }

        Settings.MarkProfilesOffered();
        var same = Rules.Where(r => r.Profile.Length == 0 && Settings.Profiles[0].SameOptions(r)).ToList();
        if (same.Count == 0)
        {
            return;
        }

        var names = string.Join(", ", same.Take(3).Select(r => r.DisplayName))
            + (same.Count > 3 ? " " + Loc.Format("ProfilesOfferMore", same.Count - 3) : string.Empty);
        Prompt = new PendingConfirm(
            Loc.Get("ProfilesOfferTitle"),
            Loc.Plural("ProfilesOfferText", same.Count) + " " + names,
            Loc.Get("ProfilesOfferFollow"),
            Loc.Get("ProfilesOfferKeep"),
            () =>
            {
                foreach (var rule in same)
                {
                    rule.Profile = ProcessRule.ActiveProfileKey;
                }

                PersistAsync();
                SyncFollowers();
            });
    }

    private void OnRuleStatusesChanged(IReadOnlyDictionary<Guid, RuleLiveStatus> live)
    {
        foreach (var rule in Rules)
        {
            if (!rule.IsEnabled)
            {
                if (rule.LiveStatus != RuleLiveStatus.Idle)
                {
                    rule.LiveStatus = RuleLiveStatus.Idle;
                }

                continue;
            }

            var next = live.TryGetValue(rule.Id, out var status) ? status : RuleLiveStatus.Idle;
            if (rule.LiveStatus != next)
            {
                rule.LiveStatus = next;
            }
        }

        // The game can start, or be matched for the first time, after the editor opened.
        Editor?.RefreshLiveLevel();
    }

    private void OnBackgroundVolumeLearned(IReadOnlyList<Guid> ruleIds, int percent)
    {
        foreach (var rule in Rules.Where(r => ruleIds.Contains(r.Id)))
        {
            rule.BackgroundVolume = percent;
        }

        if (Editor is { } editor && ruleIds.Contains(editor.RuleId))
        {
            editor.ApplyLearnedBackgroundVolume(percent);
        }

        PersistAsync();
        UiRefresh.Request();
    }

    /// <summary>In-front level of the rule's running game (5-100), or null when it is not running. Call on the UI thread.</summary>
    private Task<int?> ReadLiveLevelAsync(Guid ruleId, string executableName)
    {
        var matched = _ruleEngine.FindProcess(ruleId);
        return Task.Run(() => (matched ?? FindProcessByName(executableName)) is { } pid && _ruleEngine.ReadFrontLevel(pid) is { } level
            ? Math.Clamp((int)Math.Round(level * 100f), 5, 100)
            : (int?)null);
    }

    /// <summary>Running apps for the "Apps to lower" list, read in the background.</summary>
    public async Task<IReadOnlyList<AppChoice>> ReadAppsToLowerAsync()
    {
        var sound = _ruleEngine.ReadAudioAppPathsAsync();
        var windows = await _processCatalog.GetRunningProcessesAsync().ConfigureAwait(false);
        return AppChoice.Build(await sound.ConfigureAwait(false), windows, Path.GetFileName(Environment.ProcessPath));
    }

    private static int? FindProcessByName(string executableName)
    {
        var name = Path.GetFileNameWithoutExtension(executableName.Trim());
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        var processes = Process.GetProcessesByName(name);
        try
        {
            return processes.Length > 0 ? processes[0].Id : null;
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }

    partial void OnIsPausedChanged(bool value) => _ruleEngine.IsPaused = value;

    partial void OnCurrentSectionChanged(AppSection value)
    {
        OnPropertyChanged(nameof(IsRulesSection));
        OnPropertyChanged(nameof(ShowAddButton));
    }

    partial void OnEditorChanged(RuleEditorViewModel? value)
    {
        OnPropertyChanged(nameof(IsEditorOpen));
        OnPropertyChanged(nameof(ShowAddButton));
    }

    partial void OnHasRulesChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowRulesEmpty));
        OnPropertyChanged(nameof(ShowSearchEmpty));
    }

    partial void OnHasVisibleRulesChanged(bool value) => OnPropertyChanged(nameof(ShowSearchEmpty));

    partial void OnRulesSearchTextChanged(string value)
    {
        OnPropertyChanged(nameof(FilteredRules));
        RefreshRuleVisibility();
    }

    public void Navigate(AppSection section) => Go(new NavEntry(section, null, false));

    /// <summary>New rule page; <paramref name="prefill"/> goes to the executable when it ends in .exe, else to the title.</summary>
    public void OpenAddEditor(string? prefill = null, bool pickProcess = false)
    {
        Go(AddEntry);
        if (Editor is not { } editor)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(prefill))
        {
            if (prefill.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                editor.ExecutableName = prefill;
            }
            else
            {
                // Store and search names often miss what the window adds ("™", a version), so they match the start.
                editor.WindowTitle = prefill;
                editor.TitleMode = TitleMode.StartsWith;
            }
        }

        if (pickProcess)
        {
            _ = OpenPickerWhenLoadedAsync(editor);
        }
    }

    private static async Task OpenPickerWhenLoadedAsync(RuleEditorViewModel editor)
    {
        await editor.RefreshProcessSnapshotAsync().ConfigureAwait(false);
        UiDispatch.Post(editor.OpenProcessPicker);
    }

    public void OpenEditEditor(ProcessRule rule) => Go(new NavEntry(AppSection.Rules, rule.Id, false));

    private bool _scanningGames;

    /// <summary>Installed games, null until the first scan ends.</summary>
    public IReadOnlyList<InstalledGame>? Games { get; private set; }

    /// <summary>Looks for installed games in the background, once unless <paramref name="again"/>.</summary>
    public void LoadGames(bool again = false)
    {
        if (_scanningGames || (Games is not null && !again))
        {
            return;
        }

        _scanningGames = true;
        _ = Task.Run(() =>
        {
            List<InstalledGame> games = [];
            try
            {
                games = GameLibrary.Scan();
                AppIcons.Load(games.Select(g => g.Exe));
            }
            catch (Exception e)
            {
                // An empty page beats one stuck on "Looking for games" forever.
                Debug.WriteLine($"[Borderless] game scan failed: {e.Message}");
            }
            finally
            {
                UiDispatch.Post(() =>
                {
                    Games = games;
                    _scanningGames = false;
                    UiRefresh.Request();
                });
            }
        });
    }

    /// <summary>The rule for a game: same program, else same title.</summary>
    public ProcessRule? RuleFor(InstalledGame game)
    {
        var exe = Path.GetFileName(game.Exe);
        // Same comparison as the engine (ProcessRule.MatchExecutable): file name only, trimmed.
        return Rules.FirstOrDefault(r => exe is not null && string.Equals(Path.GetFileName(r.ExecutableName)?.Trim(), exe, StringComparison.OrdinalIgnoreCase))
            ?? Rules.FirstOrDefault(r => string.Equals(r.WindowTitle, game.Name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The game's rule page, or a new rule for its program.</summary>
    public void OpenGame(InstalledGame game)
    {
        if (RuleFor(game) is { } rule)
        {
            OpenEditEditor(rule);
        }
        else
        {
            OpenAddEditor(Path.GetFileName(game.Exe) ?? game.Name);
        }
    }

    /// <summary>The page of the rule that matches this window, or a new unsaved rule filled in for it.</summary>
    public void OpenRuleFor(AppWindow window)
    {
        Prompt = null;
        if (RuleEngineService.FindRule(Rules, window.Title, window.ExecutableName) is { } rule)
        {
            OpenEditEditor(rule);
            return;
        }

        Guard(() =>
        {
            if (CurrentEntry != AddEntry)
            {
                _back.Push(CurrentEntry);
                _forward.Clear();
            }

            Show(AddEntry);
            Editor!.WindowTitle = window.Title;
            Editor.ExecutableName = window.ExecutableName;
        });
    }

    /// <summary>Flips one option of the rule for this window, or of the profile it follows, and saves it; returns the note to show (Sub null: the window title).</summary>
    public (string Text, string? Sub) ToggleFor(AppWindow? window, HotkeyAction action)
    {
        if (IsPaused)
        {
            return (Loc.Get("RulesPaused"), null);
        }

        if (window is not { } w || RuleEngineService.FindRule(Rules, w.Title, w.ExecutableName) is not { } rule)
        {
            return (Loc.Get("NoteNoRule"), null);
        }

        if (!rule.IsEnabled)
        {
            return (Loc.Get("NoteRuleOff"), null);
        }

        if (Settings.ProfileFor(rule) is { } profile)
        {
            var state = Settings.ToggleProfileOption(profile, action);
            return (Loc.Get($"Note{action}{(state ? "On" : "Off")}"),
                ProfileGamesText(profile));
        }

        var on = action switch
        {
            HotkeyAction.Borderless => rule.IsBorderless = !rule.IsBorderless,
            HotkeyAction.CursorLock => rule.LockCursor = !rule.LockCursor,
            _ => rule.MuteInBackground = !rule.MuteInBackground
        };
        OnRuleSwitched(rule);
        return (Loc.Get($"Note{action}{(on ? "On" : "Off")}"), null);
    }

    public void ToggleRule(Guid ruleId)
    {
        if (Rules.FirstOrDefault(r => r.Id == ruleId) is { } rule)
        {
            rule.IsEnabled = !rule.IsEnabled;
            OnRuleSwitched(rule);
        }
    }

    private void OnRuleSwitched(ProcessRule rule)
    {
        if (Editor?.RuleId == rule.Id)
        {
            Editor.ApplySavedSwitches(rule);
        }

        PersistAsync();
        _ruleEngine.ApplyNow();
        UiRefresh.Request();
    }

    /// <summary>Asks what to do with the rules of a file, then adds them.</summary>
    public void RequestImport(string json)
    {
        if (RuleImport.Parse(json) is not { } imported)
        {
            MessageDialog.Error(Loc.Get("ImportInvalid"), AppMetadata.Product);
            return;
        }

        if (imported.Count == 0)
        {
            MessageDialog.Warning(Loc.Get("ImportEmpty"), AppMetadata.Product);
            return;
        }

        var same = imported.Count(i => Rules.Any(r => r.HasSameMatchKey(i)));
        var added = imported.Count - same;
        var title = Loc.Plural("ImportTitle", imported.Count);
        var text = string.Join(' ', new[]
        {
            added > 0 ? Loc.Plural("ImportNew", added) : null,
            same > 0 ? Loc.Plural("ImportSame", same) : null
        }.OfType<string>());
        Prompt = same == 0
            ? new PendingConfirm(title, text, Loc.Get("ImportConfirm"), Loc.Get("Cancel"), () => Import(imported, replace: false))
            : new PendingConfirm(title, text, Loc.Format("ImportReplace", same), Loc.Get("Cancel"), () => Import(imported, replace: true))
            {
                // With nothing new, keeping mine is the same as Cancel.
                AltLabel = added > 0 ? Loc.Get("ImportKeep") : null,
                OnAlt = () => Import(imported, replace: false)
            };
    }

    private void Import(List<ProcessRule> imported, bool replace)
    {
        var replacesOpenRule = replace
            && Rules.FirstOrDefault(r => r.Id == Editor?.RuleId) is { } open
            && imported.Exists(open.HasSameMatchKey);
        if (!replacesOpenRule)
        {
            Merge();
            return;
        }

        Guard(() =>
        {
            Merge();
            Show(CurrentEntry);
        });

        void Merge()
        {
            var merged = RuleImport.Merge(Rules, imported, replace);
            for (var i = 0; i < merged.Count; i++)
            {
                if (i >= Rules.Count)
                {
                    Rules.Add(merged[i]);
                }
                else if (Rules[i] != merged[i])
                {
                    merged[i].LiveStatus = Rules[i].LiveStatus;
                    Rules[i] = merged[i];
                }
            }

            PersistAsync();
        }
    }

    public void GoBack() => Step(_back, _forward);

    public void GoForward() => Step(_forward, _back);

    // A page the editor was opened from (rules list, games), not another rule page.
    private static bool IsListPage(NavEntry entry) => entry.RuleId is null && !entry.IsAdd;

    /// <summary>Breadcrumb and Escape: back to the page it was opened from, else the rules list.</summary>
    public void LeaveEditor()
    {
        if (_back.TryPeek(out var previous) && IsListPage(previous))
        {
            GoBack();
        }
        else
        {
            Navigate(AppSection.Rules);
        }
    }

    public void AcceptPrompt()
    {
        var prompt = Prompt;
        Prompt = null;
        prompt?.OnConfirm();
    }

    public void AcceptPromptAlt()
    {
        var prompt = Prompt;
        Prompt = null;
        prompt?.OnAlt?.Invoke();
    }

    /// <summary>Ends a resolution test; keeping it lets rules use that mode on that monitor.</summary>
    public void EndTest(bool keep)
    {
        if (DisplayModes.EndTest(keep) is { } tested && !DisplayModes.IsTested(tested.MonitorId, tested.Mode))
        {
            Settings.TestedModes = [.. Settings.TestedModes, tested];
        }
    }

    public void DismissPrompt() => Prompt = null;

    public void RequestDeleteRule(ProcessRule rule) => Prompt = new PendingConfirm(
        Loc.Get("DeleteRuleTitle"),
        string.Format(Loc.Get("DeleteRuleText"), rule.DisplayName),
        Loc.Get("DeleteRuleConfirm"),
        Loc.Get("Cancel"),
        () =>
        {
            var wasOpen = Editor?.RuleId == rule.Id;
            DeleteRule(rule);
            if (wasOpen)
            {
                FinishEditing();
            }
        });

    public void RequestDeleteEditedRule()
    {
        if (Editor is not null && Rules.FirstOrDefault(r => r.Id == Editor.RuleId) is { } rule)
        {
            RequestDeleteRule(rule);
        }
    }

    private NavEntry CurrentEntry =>
        Editor is null ? new NavEntry(CurrentSection, null, false)
        : Rules.Any(r => r.Id == Editor.RuleId) ? new NavEntry(AppSection.Rules, Editor.RuleId, false)
        : AddEntry;

    private void Go(NavEntry target)
    {
        if (target == CurrentEntry)
        {
            return;
        }

        Guard(() =>
        {
            _back.Push(CurrentEntry);
            _forward.Clear();
            Show(target);
        });
    }

    private void Step(Stack<NavEntry> from, Stack<NavEntry> to)
    {
        // Pages of rules deleted since are skipped.
        while (from.TryPeek(out var next) && next.RuleId is { } id && Rules.All(r => r.Id != id))
        {
            from.Pop();
        }

        if (from.Count == 0)
        {
            return;
        }

        Guard(() =>
        {
            to.Push(CurrentEntry);
            Show(from.Pop());
        });
    }

    /// <summary>Runs <paramref name="proceed"/> now, or after the user agrees to drop unsaved rule edits.</summary>
    private void Guard(Action proceed)
    {
        if (Editor is { IsDirty: true })
        {
            Prompt = new PendingConfirm(Loc.Get("DiscardChangesTitle"), Loc.Get("DiscardChangesText"), Loc.Get("DiscardChanges"), Loc.Get("KeepEditing"), proceed);
            return;
        }

        proceed();
    }

    private void Show(NavEntry entry)
    {
        CurrentSection = entry.Section;
        Editor = entry.IsAdd
            ? new RuleEditorViewModel(_processCatalog, Settings.CreateRuleDefaults(), ReadLiveLevelAsync)
            : entry.RuleId is { } id && Rules.FirstOrDefault(r => r.Id == id) is { } rule
                ? new RuleEditorViewModel(_processCatalog, rule, ReadLiveLevelAsync)
                : null;
        if (Editor is not null)
        {
            _ = Editor.RefreshProcessSnapshotAsync();
        }
    }

    /// <summary>Save, Cancel and Delete end the page without asking: back to the page it was opened from, else the list.</summary>
    private void FinishEditing()
    {
        _forward.Clear();
        if (_back.TryPeek(out var previous) && IsListPage(previous))
        {
            Show(_back.Pop());
        }
        else
        {
            _back.Push(CurrentEntry);
            Show(ListEntry);
        }
    }

    [RelayCommand]
    private void CloseEditor() => FinishEditing();

    [RelayCommand]
    private void SaveEditor()
    {
        if (Editor is null || !Editor.TryBuild(out var rule) || rule is null)
        {
            return;
        }

        if (Rules.Any(r => r.Id != rule.Id && r.HasSameMatchKey(rule)))
        {
            Editor.ValidationMessage = Loc.Get("ValidationDuplicateRule");
            return;
        }

        AddOrUpdateRule(rule);
        FinishEditing();
    }

    public void AddOrUpdateRule(ProcessRule rule)
    {
        var duplicate = Rules.FirstOrDefault(r => r.Id != rule.Id && r.HasSameMatchKey(rule));
        if (duplicate is not null)
        {
            return;
        }

        var existing = Rules.FirstOrDefault(r => r.Id == rule.Id);
        if (existing is null)
        {
            Rules.Add(rule);
        }
        else
        {
            var index = Rules.IndexOf(existing);
            rule.LiveStatus = existing.LiveStatus;
            Rules[index] = rule;
        }

        PersistAsync();
    }

    [RelayCommand]
    private void DeleteRule(ProcessRule? rule)
    {
        if (rule is null)
        {
            return;
        }

        Rules.Remove(rule);
        PersistAsync();
    }

    [RelayCommand]
    private void ClearRulesSearch()
    {
        RulesSearchText = string.Empty;
    }

    private void OnRulesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RefreshRuleVisibility();
    }

    private void PersistAsync()
    {
        RefreshRuleVisibility();
        PushRulesToEngine();

        var snapshot = Rules.ToList();
        _lastSave = _lastSave.ContinueWith(_ => SaveRules(snapshot), TaskScheduler.Default);
        RulesSaved?.Invoke();
    }

    private void SaveRules(List<ProcessRule> rules)
    {
        try
        {
            _ruleStore.Save(rules);
            _unsavedRules = null;
        }
        catch (Exception ex)
        {
            // One message until a save works again, not one per change.
            var first = _unsavedRules is null;
            _unsavedRules = rules;
            if (first)
            {
                UiDispatch.Post(() => MessageDialog.Error(Loc.Format("RulesNotSaved", ex.Message), AppMetadata.Product));
            }
        }
    }

    /// <summary>Blocks until queued rule saves are on disk, and tries a failed one again (app exit).</summary>
    public void FlushSave()
    {
        if (_lastSave.Wait(TimeSpan.FromSeconds(5)) && _unsavedRules is { } rules)
        {
            SaveRules(rules);
        }
    }

    private void PushRulesToEngine() => _ruleEngine.UpdateRules(Rules);

    private void RefreshRuleVisibility()
    {
        HasRules = Rules.Count > 0;
        HasVisibleRules = Rules.Any(MatchesRulesSearch);
    }

    private bool MatchesRulesSearch(ProcessRule rule)
    {
        if (string.IsNullOrWhiteSpace(RulesSearchText))
        {
            return true;
        }

        var query = RulesSearchText.Trim();
        return ContainsIgnoreCase(rule.DisplayName, query)
            || ContainsIgnoreCase(rule.ExecutableName, query)
            || ContainsIgnoreCase(rule.WindowTitle, query);
    }

    private static bool ContainsIgnoreCase(string? value, string query) =>
        !string.IsNullOrWhiteSpace(value)
        && value.Contains(query, StringComparison.OrdinalIgnoreCase);
}

/// <summary>A confirmation shown by the shell; <see cref="OnConfirm"/> runs when the user accepts.</summary>
public sealed record PendingConfirm(string Title, string Text, string ConfirmLabel, string CancelLabel, Action OnConfirm)
{
    /// <summary>Optional second way to say yes, shown between the two buttons.</summary>
    public string? AltLabel { get; init; }

    public Action? OnAlt { get; init; }
}
