using AwAUI.Controls;
using AwAUI.Svg;
using AwAUI.UI;
using Borderless.App.Localization;
using Borderless.App.Models;
using Borderless.App.ViewModels;

namespace Borderless.App.Views;

public partial class RuleEditorPage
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

    /// <summary>One line of text with every case-insensitive match of <paramref name="filter"/> marked.</summary>
    private static Node Marked(string text, string? filter)
    {
        var line = new Span { Class = "mk-line" };
        var f = filter?.Trim();
        var from = 0;
        while (!string.IsNullOrEmpty(f) && from < text.Length)
        {
            var at = text.IndexOf(f, from, StringComparison.OrdinalIgnoreCase);
            if (at < 0)
            {
                break;
            }

            if (at > from)
            {
                line.Children.Add(new Text(text[from..at]));
            }

            line.Children.Add(new Span { Class = "hl", Children = [new Text(text.Substring(at, f.Length))] });
            from = at + f.Length;
        }

        if (from < text.Length)
        {
            line.Children.Add(new Text(text[from..]));
        }

        return line;
    }

    // Keyboard row in the process list; reset when the filter changes.
    private int _active;
    private string? _activeFilter;

    private int ActiveIndex(RuleEditorViewModel ed)
    {
        if (_activeFilter != ed.ExecutableName)
        {
            _activeFilter = ed.ExecutableName;
            _active = 0;
        }

        return Math.Clamp(_active, 0, Math.Max(0, ed.FilteredProcesses.Count - 1));
    }

    private void HoverItem(int index)
    {
        if (_active != index)
        {
            _active = index;
            Invalidate();
        }
    }

    private void OnExecKey(RuleEditorViewModel ed, KeyEvent e)
    {
        var count = ed.FilteredProcesses.Count;
        if (e.Key is "ArrowDown" or "ArrowUp")
        {
            e.PreventDefault();
            if (!ed.IsProcessPickerOpen)
            {
                ed.OpenProcessPicker();
                return;
            }

            _active = Math.Clamp(ActiveIndex(ed) + (e.Key == "ArrowDown" ? 1 : -1), 0, Math.Max(0, count - 1));
            Invalidate();
        }
        else if (e.Key == "Enter" && ed.IsProcessPickerOpen && count > 0)
        {
            e.PreventDefault();
            ed.SelectProcess(ed.FilteredProcesses[ActiveIndex(ed)]);
        }
    }

    private static void SetAudio(RuleEditorViewModel ed, bool on, int level)
    {
        ed.MuteInBackground = on;
        ed.BackgroundVolume = level;
    }
}
