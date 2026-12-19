using Borderless.App.Localization;
using Borderless.App.Models;
using Borderless.App.Native;

namespace Borderless.App.Views;

/// <summary>Process priority and power plan while the game is in front.</summary>
public partial class PerformanceOptions
{
    private static readonly GamePriority[] Priorities = Enum.GetValues<GamePriority>();

    private readonly List<PowerPlan> _plans = PowerPlans.List();

    public GamePriority Priority { get; set; }

    public Action<GamePriority>? PriorityChanged { get; set; }

    /// <summary>GUID of the plan; empty = don't change.</summary>
    public string Plan { get; set; } = "";

    public Action<string>? PlanChanged { get; set; }

    private Guid PlanId => Guid.TryParse(Plan, out var id) ? id : Guid.Empty;

    // Empty = don't change. A stored plan that is gone from this PC stays in the list, marked as missing.
    private List<Guid> PlanIds => [.. _plans.Select(p => p.Id).Prepend(Guid.Empty).Append(PlanId).Distinct()];

    private void OnPlanChanged(int index)
    {
        if (index >= 0 && index < PlanIds.Count)
        {
            PlanChanged?.Invoke(index == 0 ? string.Empty : PlanIds[index].ToString());
        }
    }

    private static string? PriorityText(object? item) => item is GamePriority priority
        ? Loc.Get(priority == GamePriority.Unchanged ? "DontChange" : "Priority" + priority)
        : null;

    private string? PlanText(object? item) => item is Guid id
        ? id == Guid.Empty ? Loc.Get("DontChange") : _plans.Find(p => p.Id == id)?.Name ?? Loc.Get("PowerPlanMissing")
        : null;
}
