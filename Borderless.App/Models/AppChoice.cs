using System.IO;

namespace Borderless.App.Models;

/// <summary>One app in the "Apps to lower" list.</summary>
public sealed record AppChoice(string Name, string Title, string? Path, bool HasSound)
{
    /// <summary>One row per executable: apps with sound first, then other apps with a window, by name.</summary>
    public static IReadOnlyList<AppChoice> Build(IEnumerable<string> soundPaths, IEnumerable<ProcessSuggestion> windows, string? own)
    {
        var apps = new Dictionary<string, AppChoice>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in soundPaths)
        {
            var name = System.IO.Path.GetFileName(path);
            apps.TryAdd(name, new AppChoice(name, string.Empty, path, true));
        }

        foreach (var window in windows)
        {
            if (!apps.TryGetValue(window.ExecutableName, out var app))
            {
                apps[window.ExecutableName] = new AppChoice(window.ExecutableName, window.WindowTitle, window.Path, false);
            }
            else if (app.Title.Length == 0)
            {
                apps[window.ExecutableName] = app with { Title = window.WindowTitle };
            }
        }

        return [.. apps.Values
            .Where(a => a.Name.Length > 0 && !Same(a.Name, own))
            .OrderByDescending(a => a.HasSound)
            .ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)];
    }

    public static IReadOnlyList<AppChoice> Filter(IEnumerable<AppChoice> apps, IReadOnlyCollection<string> chosen, string query)
    {
        query = query.Trim();
        return [.. apps.Where(a => !chosen.Contains(a.Name, StringComparer.OrdinalIgnoreCase)
            && (a.Name.Contains(query, StringComparison.OrdinalIgnoreCase) || a.Title.Contains(query, StringComparison.OrdinalIgnoreCase)))];
    }

    /// <summary>The executable a typed text stands for ("foo" and "C:\x\foo.exe" are foo.exe), or null when it cannot be one.</summary>
    public static string? TypedName(string query)
    {
        var name = System.IO.Path.GetFileName(query.Trim().Trim('"')).Trim();
        if (name.Length == 0 || name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0)
        {
            return null;
        }

        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name : name + ".exe";
    }

    /// <summary>What the "Add" row offers: a typed name nothing listed matches, or a full file name that is not listed.</summary>
    public static string? Offer(IReadOnlyCollection<AppChoice> shown, IReadOnlyCollection<string> chosen, string query) =>
        TypedName(query) is { } name
        && !chosen.Contains(name, StringComparer.OrdinalIgnoreCase)
        && (shown.Count == 0 || (Same(name, query.Trim()) && !shown.Any(a => Same(a.Name, name))))
            ? name
            : null;

    /// <summary>The list with <paramref name="name"/> added, or the same list when it is already there.</summary>
    public static IReadOnlyList<string> Add(IReadOnlyList<string> chosen, string name) =>
        name.Length == 0 || chosen.Contains(name, StringComparer.OrdinalIgnoreCase) ? chosen : [.. chosen, name];

    private static bool Same(string a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
