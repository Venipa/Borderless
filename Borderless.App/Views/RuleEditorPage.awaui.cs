using AwAUI.Controls;
using AwAUI.Svg;
using AwAUI.UI;
using Borderless.App.Localization;
using Borderless.App.Models;
using Borderless.App.Native;
using Borderless.App.ViewModels;

namespace Borderless.App.Views;

public partial class RuleEditorPage
{
    private static readonly Node SearchIcon = new Svg(Icons.Search) { Class = "ico search-icon" };

    private readonly Ref<Element> _execHost = new();
    private readonly Ref<Element> _titleInput = new();
    private readonly SmoothWheel _wheel = new();
    private readonly PickerKeys _pickerKeys = new();
    private IDisposable? _refresh;
    private int _openPickerVersion;

    private static MainViewModel Vm => BorderlessApp.MainViewModel;

    private static RuleEditorViewModel? Editor => Vm.Editor;

    protected override void OnMount()
    {
        _refresh = UiRefresh.Subscribe(Invalidate);
        _ = FocusTitleAsync();
    }

    protected override void OnUnmount() => _refresh?.Dispose();

    // Focus the title box once the drill-in has settled: focusing mid-scale scrolls the whole shell to reveal it.
    private async Task FocusTitleAsync()
    {
        await Task.Delay(220).ConfigureAwait(false);
        UiDispatch.Post(() => _titleInput.Current?.Focus());
    }
    private static Node? ClearButton(string? text, Action clear) =>
        string.IsNullOrEmpty(text)
            ? null
            : new AwAUI.Controls.Button
            {
                Class = "icon-btn",
                AriaLabel = Loc.Get("ClearSearchTooltip"),
                OnClick = _ => clear(),
                Children = [new Svg(Icons.X) { Class = "ico-sm" }],
            };

    private static int MatchIndex(RuleEditorViewModel ed)
    {
        for (var i = 0; i < ed.MatchConditionOptions.Count; i++)
        {
            if (ed.MatchConditionOptions[i].Value == ed.MatchCondition)
            {
                return i;
            }
        }

        return 0;
    }

    private static void OnMatchChanged(RuleEditorViewModel ed, int index)
    {
        if (index >= 0 && index < ed.MatchConditionOptions.Count)
        {
            ed.MatchCondition = ed.MatchConditionOptions[index].Value;
        }
    }

    private static string? MatchText(object? item) => (item as MatchConditionOption)?.DisplayName;

    private static bool IsSaved(RuleEditorViewModel ed) => Vm.Rules.Any(r => r.Id == ed.RuleId);

    /// <summary>Picker, then the dimension dialog; anything else bubbles to the shell (back to the list).</summary>
    private static void OnKey(RuleEditorViewModel ed, KeyEvent e)
    {
        if (e.Key != "Escape")
        {
            return;
        }

        if (ed.IsProcessPickerOpen)
        {
            e.PreventDefault();
            ed.CloseProcessPicker();
        }
        else if (ed.IsDimensionDialogOpen)
        {
            e.PreventDefault();
            ed.CancelDimensionDialogCommand.Execute(null);
        }
    }

    private async Task OpenPickerAsync(RuleEditorViewModel ed, bool refreshSnapshot)
    {
        if (ExecutableFile.IsChoosing)
        {
            return;
        }

        var version = Interlocked.Increment(ref _openPickerVersion);
        if (refreshSnapshot || ed.AllProcesses.Count == 0)
        {
            await ed.RefreshProcessSnapshotAsync();
            AppIcons.Load(ed.AllProcesses.Select(p => p.Path));
        }

        if (version == _openPickerVersion)
        {
            UiDispatch.Post(ed.OpenProcessPicker);
        }
    }

    // Focus moving into the picker list cannot happen (it prevents pointer focus), so any focus loss closes it.
    private void OnExecFocusOut(RuleEditorViewModel ed, FocusEvent e)
    {
        if (e.RelatedTarget is { } target && _execHost.Current?.IsInclusiveAncestorOf(target) == true)
        {
            return;
        }

        ed.CloseProcessPicker();
    }

    private static List<PickerRow> ProcessRows(IReadOnlyList<ProcessSuggestion> processes) =>
        [.. processes.Select(p => new PickerRow(PickerRowKind.App, p.ExecutableName, p.WindowTitle, p.Path))];

    // Opens again after a pick or Escape.
    private static void OnExecChanged(RuleEditorViewModel ed, string name)
    {
        ed.ExecutableName = name;
        ed.OpenProcessPicker();
    }

    private static void ChooseExecutable(RuleEditorViewModel ed)
    {
        ed.CloseProcessPicker();
        _ = ExecutableFile.ChooseAsync(name => ed.ExecutableName = name);
    }

    private void OnExecKey(RuleEditorViewModel ed, KeyEvent e)
    {
        if (ed.IsProcessPickerOpen)
        {
            _pickerKeys.Handler?.Invoke(e);
        }
        else if (e.Key is "ArrowDown" or "ArrowUp")
        {
            e.PreventDefault();
            ed.OpenProcessPicker();
        }
    }

    private static void SetAudio(RuleEditorViewModel ed, bool on, int level)
    {
        ed.MuteInBackground = on;
        ed.BackgroundVolume = level;
    }
}
