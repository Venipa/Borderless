namespace Borderless.App.Models;

/// <summary>A profile: options that new rules start with and that following rules copy.</summary>
public sealed class RuleDefaults
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Empty for the first profile, shown as the translated "Default".</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Default match logic for new rules. Default: <see cref="MatchCondition.Both"/>.</summary>
    public MatchCondition MatchCondition { get; set; } = MatchCondition.Both;

    public bool IsBorderless { get; set; } = true;

    public bool IsAlwaysOnTop { get; set; }

    public bool IsExpandToScreen { get; set; } = true;

    public bool MuteInBackground { get; set; }

    public int BackgroundVolume { get; set; }

    public int? ForegroundVolume { get; set; }

    public bool LockCursor { get; set; }

    public bool HideCursor { get; set; }

    public bool RemoveGameMenus { get; set; }

    public bool HideTaskbar { get; set; }

    public bool LowerOtherApps { get; set; }

    public GamePriority Priority { get; set; }

    public string PowerPlan { get; set; } = string.Empty;

    public bool IsEnabled { get; set; } = true;

    public RuleDefaults Clone() => (RuleDefaults)MemberwiseClone();

    /// <summary>The options a rule takes over while it follows this profile (not monitor, size or matching).</summary>
    public void CopyTo(ProcessRule rule)
    {
        rule.IsBorderless = IsBorderless;
        rule.IsAlwaysOnTop = IsAlwaysOnTop;
        // A custom size replaces Max size, so the profile's Max size only counts without one.
        rule.IsExpandToScreen = IsExpandToScreen && !rule.UseCustomDimension;
        rule.MuteInBackground = MuteInBackground;
        rule.BackgroundVolume = BackgroundVolume;
        rule.ForegroundVolume = ForegroundVolume;
        rule.LockCursor = LockCursor;
        rule.HideCursor = HideCursor;
        rule.RemoveGameMenus = RemoveGameMenus;
        rule.HideTaskbar = HideTaskbar;
        rule.LowerOtherApps = LowerOtherApps;
        rule.Priority = Priority;
        rule.PowerPlan = PowerPlan;
    }

    public bool SameOptions(ProcessRule rule) =>
        rule.IsBorderless == IsBorderless
        && rule.IsAlwaysOnTop == IsAlwaysOnTop
        && rule.IsExpandToScreen == (IsExpandToScreen && !rule.UseCustomDimension)
        && rule.MuteInBackground == MuteInBackground
        && rule.BackgroundVolume == BackgroundVolume
        && rule.ForegroundVolume == ForegroundVolume
        && rule.LockCursor == LockCursor
        && rule.HideCursor == HideCursor
        && rule.RemoveGameMenus == RemoveGameMenus
        && rule.HideTaskbar == HideTaskbar
        && rule.LowerOtherApps == LowerOtherApps
        && rule.Priority == Priority
        && rule.PowerPlan == PowerPlan;
}

public sealed class AppSettings
{
    /// <summary>Read only to move settings from before profiles; then the first profile.</summary>
    public RuleDefaults Defaults { get; set; } = new();

    public List<RuleDefaults>? Profiles { get; set; }

    public Guid ActiveProfile { get; set; }

    /// <summary>True once the "let your rules follow the profile" question was asked.</summary>
    public bool ProfilesOffered { get; set; }

    public bool StartOnStartup { get; set; }

    public bool CloseToTray { get; set; }

    public bool StartInTray { get; set; }

    /// <summary>
    /// UI language culture name (e.g. de, es-ES). Empty = system / OS default.
    /// </summary>
    public string UiLanguage { get; set; } = string.Empty;

    public bool UpdaterEnabled { get; set; }

    /// <summary>When true, apply updates immediately without asking.</summary>
    public bool AutoUpdateWithoutConfirmation { get; set; }

    /// <summary>
    /// When true (default), show the update dialog when a new version is found.
    /// When false, only the sidebar update hint is shown.
    /// Nullable so older settings.json without the key still default to on.
    /// </summary>
    public bool? ShowUpdateDialog { get; set; }

    /// <summary>Fade game volume between its in-front and background levels instead of switching at once.</summary>
    public bool FadeVolume { get; set; } = true;

    public FadeSpeed FadeSpeed { get; set; } = FadeSpeed.Medium;

    public AppTheme Theme { get; set; }

    /// <summary>Executable names that rules with "Lower other apps" lower.</summary>
    public List<string> LowerApps { get; set; } = [];

    public int LowerAppsLevel { get; set; } = 30;

    /// <summary>Modes the user kept after a test. Only these are used by rules.</summary>
    public List<TestedMode> TestedModes { get; set; } = [];

    public bool HotkeysEnabled { get; set; }

    // Key combinations; empty = not set.
    public string HotkeyAddRule { get; set; } = "Ctrl+Alt+N";

    public string HotkeyBorderless { get; set; } = "Ctrl+Alt+B";

    public string HotkeyCursorLock { get; set; } = "Ctrl+Alt+L";

    public string HotkeyGameVolume { get; set; } = "Ctrl+Alt+V";

    public string HotkeyNextProfile { get; set; } = "Ctrl+Alt+P";

    /// <summary>Games page shows a list instead of box art.</summary>
    public bool GamesAsList { get; set; }

    /// <summary>Name of the settings tab that was open last.</summary>
    public string SettingsTab { get; set; } = nameof(Models.SettingsTab.General);

    /// <summary>Only an exact name counts; anything else is General.</summary>
    public static SettingsTab ParseTab(string? name) =>
        Enum.GetValues<SettingsTab>().FirstOrDefault(tab => tab.ToString() == name);
}

public enum SettingsTab
{
    General,
    Hotkeys,
    Audio,
    Rules,
    Updates
}

public enum AppTheme
{
    System,
    Light,
    Dark
}

public enum FadeSpeed
{
    Short,
    Medium,
    Long
}

public enum AppSection
{
    Rules,
    Defaults,
    Settings,
    Games
}
