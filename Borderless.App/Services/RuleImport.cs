using System.Text.Json;
using Borderless.App.Helpers;
using Borderless.App.Models;

namespace Borderless.App.Services;

/// <summary>Reads a rule list someone else may have written and merges it into the user's rules.</summary>
internal static class RuleImport
{
    public const int MaxBytes = 1024 * 1024;

    // Windows' own limit for a device path in DISPLAY_DEVICE.
    private const int MaxMonitorIdLength = 128;

    /// <summary>The usable rules of a file in the rules.json format, or null when it is not a list of rules.</summary>
    public static List<ProcessRule>? Parse(string json)
    {
        List<ProcessRule>? list;
        try
        {
            list = JsonSerializer.Deserialize(json, AppJson.Default.ListProcessRule);
        }
        catch (JsonException)
        {
            return null;
        }

        if (list is null)
        {
            return null;
        }

        var result = new List<ProcessRule>();
        foreach (ProcessRule? rule in list)
        {
            if (rule is null)
            {
                continue;
            }

            // JSON null gets past the non-nullable annotation.
            rule.WindowTitle = ((string?)rule.WindowTitle)?.Trim() ?? string.Empty;
            rule.ExecutableName = ((string?)rule.ExecutableName)?.Trim() ?? string.Empty;
            if (rule.WindowTitle.Length == 0 && rule.ExecutableName.Length == 0)
            {
                continue;
            }

            if (!Enum.IsDefined(rule.MatchCondition))
            {
                rule.MatchCondition = MatchCondition.Both;
            }

            rule.BackgroundVolume = rule.BackgroundVolume <= 0 ? 0 : Math.Clamp(rule.BackgroundVolume, 5, 100);
            rule.ForegroundVolume = rule.ForegroundVolume is { } front ? Math.Clamp(front, 5, 100) : null;
            rule.MonitorId = ((string?)rule.MonitorId)?.Trim() is { Length: <= MaxMonitorIdLength } monitor ? monitor : string.Empty;
            if (rule.ResolutionWidth is < 320 or > 16384 || rule.ResolutionHeight is < 200 or > 16384)
            {
                rule.ResolutionWidth = rule.ResolutionHeight = 0;
            }

            rule.RefreshRate = rule.RefreshRate is > 1 and <= 1000 ? rule.RefreshRate : 0;
            rule.Priority = Enum.IsDefined(rule.Priority) ? rule.Priority : GamePriority.Unchanged;
            rule.PowerPlan = Guid.TryParse(rule.PowerPlan, out var plan) ? plan.ToString() : string.Empty;
            rule.CustomWidth = Math.Max(0, rule.CustomWidth);
            rule.CustomHeight = Math.Max(0, rule.CustomHeight);
            rule.IsExpandToScreen &= !rule.UseCustomDimension;
            if (!result.Exists(r => r.HasSameMatchKey(rule)))
            {
                result.Add(rule);
            }
        }

        return result;
    }

    /// <summary>
    /// The rule list after the import. New rules go to the end; a rule the user already has is replaced in place (keeping its
    /// Id) when <paramref name="replace"/> is set, otherwise it stays as it is.
    /// </summary>
    public static List<ProcessRule> Merge(IReadOnlyList<ProcessRule> existing, IEnumerable<ProcessRule> imported, bool replace)
    {
        var merged = existing.ToList();
        foreach (var rule in imported)
        {
            var index = merged.FindIndex(r => r.HasSameMatchKey(rule));
            if (index < 0)
            {
                if (rule.Id == Guid.Empty || merged.Exists(r => r.Id == rule.Id))
                {
                    rule.Id = Guid.NewGuid();
                }

                merged.Add(rule);
            }
            else if (replace)
            {
                rule.Id = merged[index].Id;
                merged[index] = rule;
            }
        }

        return merged;
    }
}
