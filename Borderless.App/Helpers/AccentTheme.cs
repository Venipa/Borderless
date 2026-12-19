using AwAUI.Css;
using AwAUI.UI;
using Windows.UI.ViewManagement;
using UiColor = Windows.UI.Color;

namespace Borderless.App.Helpers;

/// <summary>
/// Feeds the Windows accent color into the Fluent theme variables of every window
/// and follows live accent changes.
/// </summary>
public static class AccentTheme
{
    private static readonly List<UIHost> Hosts = [];
    private static UISettings? _settings;
    private static bool _unavailable;
    private static StyleSheet? _sheet;

    /// <summary>Call once per window host (from ConfigureHost), on the UI thread.</summary>
    public static void Attach(UIHost host)
    {
        EnsureSettings();
        Hosts.Add(host);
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
            _settings.ColorValuesChanged += (_, _) => UiDispatch.Post(Refresh);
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

    private static StyleSheet BuildSheet(UISettings settings)
    {
        // WinUI AccentFillColorDefault: Light2 in dark mode, Dark1 in light mode.
        return StyleSheet.Parse($$"""
            {{Rule(settings.GetColorValue(UIColorType.AccentLight2), "#000000")}}
            @media (prefers-color-scheme: light) {
                {{Rule(settings.GetColorValue(UIColorType.AccentDark1), "#ffffff")}}
            }
            """, "accent");
    }

    // Hover is 90 %, pressed 80 % opacity.
    private static string Rule(UiColor fill, string text) => $$"""
        :root:root[data-aw-fluent] {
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
