using AwAUI.Css;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using Borderless.App.Models;
using Borderless.App.Native;
using Microsoft.Win32;
using Windows.UI.ViewManagement;
using UiColor = Windows.UI.Color;

namespace Borderless.App.Helpers;

/// <summary>
/// Feeds the Windows accent color into the Fluent theme variables of every window,
/// sets light or dark from the Theme setting, and follows live Windows changes.
/// </summary>
public static class AccentTheme
{
    private static readonly List<UIHost> Hosts = [];
    private static UISettings? _settings;
    private static bool _unavailable;
    private static StyleSheet? _sheet;
    private static AppTheme _mode;

    public static AppTheme Mode
    {
        get => _mode;
        set
        {
            _mode = value;
            ApplyVariant();
        }
    }

    public static bool IsDark => _mode switch
    {
        AppTheme.Dark => true,
        AppTheme.Light => false,
        // Same value AwAUI reads for the window frame.
        _ => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0,
    };

    /// <summary>Call once per window host (from ConfigureHost), on the UI thread.</summary>
    public static void Attach(UIHost host)
    {
        EnsureSettings();
        Hosts.Add(host);
        FluentTheme.SetVariant(host.Root, IsDark ? FluentThemeVariant.Dark : FluentThemeVariant.Light);
        if (_sheet is not null)
        {
            host.AddStyleSheet(_sheet);
        }
    }

    private static void EnsureSettings()
    {
        if (_settings is not null || _unavailable)
        {
            return;
        }

        try
        {
            _settings = new UISettings();
            _sheet = BuildSheet(_settings);
            // Also fires when the Windows app mode changes.
            _settings.ColorValuesChanged += (_, _) => UiDispatch.Post(() =>
            {
                Refresh();
                ApplyVariant();
            });
        }
        catch (Exception ex)
        {
            // No WinRT accent (e.g. stripped Windows): keep the theme's default accent.
            _unavailable = true;
            Console.Error.WriteLine($"[Borderless] accent unavailable: {ex.Message}");
        }
    }

    private static void Refresh()
    {
        if (_settings is null)
        {
            return;
        }

        var next = BuildSheet(_settings);
        foreach (var host in Hosts.ToList())
        {
            if (_sheet is not null)
            {
                host.RemoveStyleSheet(_sheet);
            }

            host.AddStyleSheet(next);
        }

        _sheet = next;
    }

    /// <summary>Sets every window to the current light or dark choice; call on the UI thread.</summary>
    public static void ApplyVariant()
    {
        var dark = IsDark;
        foreach (var host in Hosts)
        {
            FluentTheme.SetVariant(host.Root, dark ? FluentThemeVariant.Dark : FluentThemeVariant.Light);
        }

        // Mica takes its tint from the frame's dark flag, which AwAUI sets from Windows only.
        NativeMethods.SetDarkFrame(BorderlessApp.MainWindowHandle, dark);
    }

    private static StyleSheet BuildSheet(UISettings settings)
    {
        // WinUI AccentFillColorDefault: Light2 in dark mode, Dark1 in light mode.
        return StyleSheet.Parse($$"""
            {{Rule(settings.GetColorValue(UIColorType.AccentLight2), "#000000")}}
            {{Rule(settings.GetColorValue(UIColorType.AccentDark1), "#ffffff", """[data-theme="light"]""")}}
            """, "accent");
    }

    // Hover is 90 %, pressed 80 % opacity.
    private static string Rule(UiColor fill, string text, string theme = "") => $$"""
        :root:root[data-aw-fluent]{{theme}} {
            --aw-accent: {{Hex(fill)}};
            --aw-accent-hover: {{Rgba(fill, 0.9)}};
            --aw-accent-pressed: {{Rgba(fill, 0.8)}};
            --aw-accent-text: {{text}};
            --aw-focus: {{Hex(fill)}};
        }
        """;

    private static string Hex(UiColor c) => $"#{c.R:x2}{c.G:x2}{c.B:x2}";

    private static string Rgba(UiColor c, double alpha) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"rgba({c.R}, {c.G}, {c.B}, {alpha})");
}
