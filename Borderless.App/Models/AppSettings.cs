namespace Borderless.App.Models;

public sealed class RuleDefaults
{
    /// <summary>Default match logic for new rules. Default: <see cref="MatchCondition.Both"/>.</summary>
    public MatchCondition MatchCondition { get; set; } = MatchCondition.Both;

    public bool IsBorderless { get; set; } = true;

    public bool IsAlwaysOnTop { get; set; }

    public bool IsExpandToScreen { get; set; } = true;

    public bool UseCustomDimension { get; set; }

    public int CustomX { get; set; }

    public int CustomY { get; set; }

    public int CustomWidth { get; set; }

    public int CustomHeight { get; set; }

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
}

public sealed class AppSettings
{
    public RuleDefaults Defaults { get; set; } = new();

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
    Settings
}
