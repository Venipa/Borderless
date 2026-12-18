using AwAUI.Controls;
using AwAUI.Svg;
using AwAUI.UI;
using Borderless.App.Localization;
using Borderless.App.Models;
using Borderless.App.ViewModels;

namespace Borderless.App.Views;

public partial class RuleEditorSidebar
{
    private static readonly Node SearchIcon = new Svg(Icons.Search) { Class = "ico search-icon" };

    private readonly Ref<Element> _execHost = new();
    private readonly Ref<Element> _titleInput = new();
    private readonly SmoothWheel _wheel = new();
    private readonly SmoothWheel _pickerWheel = new();
    private IDisposable? _refresh;
    private int _openPickerVersion;

    private static MainViewModel Vm => BorderlessApp.MainViewModel;

    private static RuleEditorViewModel? Editor => Vm.Editor;

    protected override void OnMount()
    {
        _refresh = UiRefresh.Subscribe(Invalidate);
        // Focus the title box so typing and Escape work right away.
        UiDispatch.Post(() => _titleInput.Current?.Focus());
    }

    protected override void OnUnmount() => _refresh?.Dispose();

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

    /// <summary>Picker first, then the dimension dialog, then close if clean.</summary>
    private static void OnKey(RuleEditorViewModel ed, KeyEvent e)
    {
        if (e.Key != "Escape")
        {
            return;
        }

        e.PreventDefault();
        if (ed.IsProcessPickerOpen)
        {
            ed.CloseProcessPicker();
        }
        else if (ed.IsDimensionDialogOpen)
        {
            ed.CancelDimensionDialogCommand.Execute(null);
        }
        else if (!ed.IsDirty)
        {
            Vm.CloseEditorCommand.Execute(null);
        }
    }

    private async Task OpenPickerAsync(RuleEditorViewModel ed, bool refreshSnapshot)
    {
        var version = Interlocked.Increment(ref _openPickerVersion);
        if (refreshSnapshot || ed.AllProcesses.Count == 0)
        {
            await ed.RefreshProcessSnapshotAsync();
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

    private static Node Highlight(string text, string? filter)
    {
        var f = filter?.Trim();
        var at = string.IsNullOrEmpty(f) ? -1 : text.IndexOf(f, StringComparison.OrdinalIgnoreCase);
        if (at < 0)
        {
            return new Text(text);
        }

        return new Span
        {
            Children =
            [
                new Text(text[..at]),
                new Span { Class = "hl", Children = [new Text(text.Substring(at, f!.Length))] },
                new Text(text[(at + f.Length)..]),
            ],
        };
    }
}
