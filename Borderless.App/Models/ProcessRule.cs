using System.IO;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Borderless.App.Helpers;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Borderless.App.Models;

/// <summary>
/// Rule that matches a process by window title and/or executable name and applies window options.
/// </summary>
public sealed partial class ProcessRule : ObservableObject
{
    private static readonly TimeSpan RegexMatchTimeout = TimeSpan.FromMilliseconds(150);

    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Window title to match, compared as <see cref="TitleMode"/> says. Empty skips title matching.</summary>
    public string WindowTitle { get; set; } = string.Empty;

    public TitleMode TitleMode { get; set; }

    /// <summary>Rule files from before <see cref="TitleMode"/> stored regex as this flag.</summary>
    public bool UseTitleRegex
    {
        get => TitleMode == TitleMode.Regex;
        set => TitleMode = value ? TitleMode.Regex : TitleMode == TitleMode.Regex ? TitleMode.Exact : TitleMode;
    }

    /// <summary>Executable file name, e.g. game.exe. Empty skips executable matching.</summary>
    public string ExecutableName { get; set; } = string.Empty;

    /// <summary>How title and executable criteria combine. Default: <see cref="MatchCondition.Both"/>.</summary>
    public MatchCondition MatchCondition { get; set; } = MatchCondition.Both;

    public bool IsEnabled { get; set; } = true;

    /// <summary>Empty: own settings. <see cref="ActiveProfileKey"/>: the active profile. Else a profile id.</summary>
    public string Profile { get; set; } = string.Empty;

    public const string ActiveProfileKey = "*";

    public bool IsBorderless { get; set; } = true;

    public bool IsAlwaysOnTop { get; set; }

    /// <summary>Expand / max-size window to the target rect (screen or custom).</summary>
    public bool IsExpandToScreen { get; set; } = true;

    /// <summary>When true, use CustomX/Y/Width/Height instead of full monitor.</summary>
    public bool UseCustomDimension { get; set; }

    /// <summary>Custom window X. Used when <see cref="UseCustomDimension"/> is true.</summary>
    public int CustomX { get; set; }

    /// <summary>Custom window Y. Used when <see cref="UseCustomDimension"/> is true.</summary>
    public int CustomY { get; set; }

    /// <summary>Custom width. 0 = use monitor width at apply time.</summary>
    public int CustomWidth { get; set; }

    /// <summary>Custom height. 0 = use monitor height at apply time.</summary>
    public int CustomHeight { get; set; }

    /// <summary>Monitor for Max size, Custom dimension and the resolution, as its device interface path; empty = the one the window is on.</summary>
    public string MonitorId { get; set; } = string.Empty;

    /// <summary>Resolution and refresh rate of the monitor while the game runs; 0 = don't change.</summary>
    [JsonConverter(typeof(LenientIntConverter))]
    public int ResolutionWidth { get; set; }

    [JsonConverter(typeof(LenientIntConverter))]
    public int ResolutionHeight { get; set; }

    [JsonConverter(typeof(LenientIntConverter))]
    public int RefreshRate { get; set; }

    [JsonIgnore]
    public DisplayMode Resolution
    {
        get => new(ResolutionWidth, ResolutionHeight, RefreshRate);
        set => (ResolutionWidth, ResolutionHeight, RefreshRate) = (value.Width, value.Height, value.Rate);
    }

    /// <summary>Hide the taskbar on the game's monitor while the game is in front.</summary>
    public bool HideTaskbar { get; set; }

    /// <summary>Lower the apps listed in Settings while the game is in front.</summary>
    public bool LowerOtherApps { get; set; }

    /// <summary>Process priority while in front.</summary>
    public GamePriority Priority { get; set; }

    /// <summary>GUID of the Windows power plan while in front; empty = don't change. A string, so a bad one can't make the whole file unreadable.</summary>
    public string PowerPlan { get; set; } = string.Empty;

    /// <summary>Lower this game's volume while it is in the background (to <see cref="BackgroundVolume"/>).</summary>
    public bool MuteInBackground { get; set; }

    /// <summary>Background volume in percent; 0 = mute. Defaults to 0 so older rules keep muting.</summary>
    public int BackgroundVolume { get; set; }

    /// <summary>Level while in front in Custom mode (5-100); null puts back the mixer level the game had before it was lowered.</summary>
    public int? ForegroundVolume { get; set; }

    /// <summary>Clip the cursor to the matched window while it is focused. Alt+Tab releases.</summary>
    public bool LockCursor { get; set; }

    /// <summary>Hide the mouse cursor while the matched window is focused. Alt+Tab restores.</summary>
    public bool HideCursor { get; set; }

    /// <summary>Remove the window menu bar (HMENU) while the rule is active.</summary>
    public bool RemoveGameMenus { get; set; }

    /// <summary>Runtime indicator; not persisted.</summary>
    [JsonIgnore]
    [ObservableProperty]
    private RuleLiveStatus _liveStatus = RuleLiveStatus.Idle;

    public string DisplayName
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(WindowTitle))
            {
                return WindowTitle;
            }

            if (!string.IsNullOrWhiteSpace(ExecutableName))
            {
                return ExecutableName;
            }

            return Localization.Loc.Get("UntitledRule");
        }
    }

    public bool Matches(string? windowTitle, string? executableName)
    {
        var hasTitle = !string.IsNullOrWhiteSpace(WindowTitle);
        var hasExe = !string.IsNullOrWhiteSpace(ExecutableName);

        if (!hasTitle && !hasExe)
        {
            return false;
        }

        if (MatchCondition == MatchCondition.And && (!hasTitle || !hasExe))
        {
            return false;
        }

        var titleMatched = hasTitle && MatchTitle(windowTitle);
        var exeMatched = hasExe && MatchExecutable(executableName);

        return MatchCondition switch
        {
            MatchCondition.Or => titleMatched || exeMatched,
            MatchCondition.And => titleMatched && exeMatched,
            _ => (!hasTitle || titleMatched) && (!hasExe || exeMatched)
        };
    }

    public bool HasSameMatchKey(ProcessRule other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return string.Equals(WindowTitle.Trim(), other.WindowTitle.Trim(), StringComparison.Ordinal)
            && TitleMode == other.TitleMode
            && MatchCondition == other.MatchCondition
            && string.Equals(
                Path.GetFileName(ExecutableName)?.Trim() ?? string.Empty,
                Path.GetFileName(other.ExecutableName)?.Trim() ?? string.Empty,
                StringComparison.OrdinalIgnoreCase);
    }

    private bool MatchTitle(string? windowTitle)
    {
        var actual = windowTitle?.Trim() ?? string.Empty;
        var pattern = WindowTitle.Trim();

        if (TitleMode == TitleMode.Exact)
        {
            return string.Equals(actual, pattern, StringComparison.Ordinal);
        }

        if (TitleMode == TitleMode.StartsWith)
        {
            return actual.StartsWith(pattern, StringComparison.Ordinal);
        }

        if (TitleMode == TitleMode.Contains)
        {
            return actual.Contains(pattern, StringComparison.Ordinal);
        }

        try
        {
            return Regex.IsMatch(
                actual,
                pattern,
                RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
                RegexMatchTimeout);
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }

    private bool MatchExecutable(string? executableName) =>
        string.Equals(
            Path.GetFileName(executableName)?.Trim(),
            Path.GetFileName(ExecutableName)?.Trim(),
            StringComparison.OrdinalIgnoreCase);
}
