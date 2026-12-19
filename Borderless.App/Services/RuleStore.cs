using System.IO;
using System.Text.Json;
using Borderless.App.Helpers;
using Borderless.App.Models;

namespace Borderless.App.Services;

/// <summary>
/// Persists process rules as JSON under LocalApplicationData.
/// </summary>
public sealed class RuleStore
{
    private readonly DataFile<List<ProcessRule>> _file;

    public RuleStore(string? folder = null)
    {
        folder ??= Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Borderless");
        Directory.CreateDirectory(folder);
        _file = new(Path.Combine(folder, "rules.json"), AppJson.Default.ListProcessRule);
    }

    public string? UnreadablePath => _file.UnreadablePath;

    public IReadOnlyList<ProcessRule> Load()
    {
        var rules = _file.Load() ?? [];
        // JSON null gets past the non-nullable annotations.
        rules.RemoveAll(r => r is null);
        foreach (var rule in rules)
        {
            rule.WindowTitle ??= string.Empty;
            rule.ExecutableName ??= string.Empty;
        }

        return rules;
    }

    public void Save(IEnumerable<ProcessRule> rules) => _file.Save(rules.ToList());

    public static void Write(string path, IEnumerable<ProcessRule> rules) =>
        AtomicFile.WriteAllText(path, JsonSerializer.Serialize(rules.ToList(), AppJson.Default.ListProcessRule));
}
