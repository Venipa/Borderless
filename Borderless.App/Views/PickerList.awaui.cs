using AwAUI.Svg;
using AwAUI.UI;
using Borderless.App.Native;

namespace Borderless.App.Views;

public enum PickerRowKind
{
    App,
    Add,
    Header,
}

/// <summary>One line of a <see cref="PickerList"/>; headers cannot be picked.</summary>
public sealed record PickerRow(PickerRowKind Kind, string Text, string Title = "", string? Path = null);

/// <summary>Passes the keys pressed in the search field on to the list below it.</summary>
public sealed class PickerKeys
{
    public Action<KeyEvent>? Handler { get; set; }
}

/// <summary>
/// List under a search field (rule page and "Apps to lower"). Creates only the rows in view, and moving the
/// highlight redraws this list alone, not the page around it.
/// </summary>
public partial class PickerList
{
    private const int HeaderHeight = 26;
    private const int RowHeight = 52;

    private readonly SmoothWheel _wheel = new();
    private readonly Ref<Element> _box = new();
    private bool _shown;
    // -1: nothing marked, so Enter does not open the file window while there are no rows.
    private int _active = -1;
    private int _lastCount;
    private string? _lastQuery;

    public IReadOnlyList<PickerRow> Rows { get; set; } = [];

    public string Query { get; set; } = string.Empty;

    public string EmptyText { get; set; } = string.Empty;

    /// <summary>Gets the index in <see cref="Rows"/>.</summary>
    public Action<int>? Picked { get; set; }

    /// <summary>Fixed last line below the list, if any.</summary>
    public string? Footer { get; set; }

    public Action? FooterPicked { get; set; }

    public PickerKeys? Keys { get; set; }

    // The footer comes after the last row.
    private int Last => Footer is null ? Rows.Count - 1 : Rows.Count;

    protected override void OnMount() => Keys?.Handler = OnKey;

    // Scrolls the page when the list would run past the bottom of the window. Once per opening, when it has its rows.
    private void ShowWhole()
    {
        if (!_shown && Rows.Count > 0)
        {
            _shown = true;
            UiDispatch.Post(() =>
            {
                if (_box.Current is { } box)
                {
                    _ = box.GetScrollContainer()?.ScrollIntoView(box, ScrollAlignment.Nearest);
                }
            });
        }
    }

    protected override void OnUnmount() => Keys?.Handler = null;

    private void Sync()
    {
        if (_lastQuery != Query)
        {
            if (_lastQuery is not null)
            {
                UiDispatch.Post(() => _wheel.Controller.JumpTo(0, 0));
            }

            _lastQuery = Query;
            _active = -1;
        }
        else if (_lastCount != Rows.Count)
        {
            // Fewer rows must not move the mark from the last row to the footer.
            _active = _active == _lastCount ? Rows.Count : Math.Min(_active, Rows.Count - 1);
        }

        _lastCount = Rows.Count;
        _active = Settle(_active);
        ShowWhole();
    }

    private static void KeepFocus(PointerEvent e)
    {
        e.PreventDefault();
        e.StopPropagation();
    }

    private Node Row(int index)
    {
        var row = Rows[index];
        if (row.Kind == PickerRowKind.Header)
        {
            return new Text(row.Text) { Class = "picker-group" };
        }

        var lines = new Div { Class = "picker-lines", Children = [new Div { Class = "picker-exe", Children = [row.Kind == PickerRowKind.App ? Marked(row.Text) : new Text(row.Text)] }] };
        if (row.Title.Length > 0)
        {
            lines.Children.Add(new Div { Class = "picker-title", Children = [Marked(row.Title)] });
        }

        return new Div
        {
            Class = index == _active ? "picker-item picker-active" : "picker-item",
            OnClick = _ => Picked?.Invoke(index),
            OnPointerEnter = _ => Activate(index),
            Children = [Icon(row), lines],
        };
    }

    /// <summary>The program's own icon, or a neutral one until it is read.</summary>
    private static Node Icon(PickerRow row) =>
        AppIcons.Get(row.Path) is { } icon
            ? new Image { Source = icon, Class = "picker-icon" }
            : new Svg(row.Kind == PickerRowKind.Add ? Icons.Plus : Icons.AppGeneric) { Class = "picker-icon" };

    private void OnKey(KeyEvent e)
    {
        if (e.Key is "ArrowDown" or "ArrowUp")
        {
            e.PreventDefault();
            var step = e.Key == "ArrowDown" ? 1 : -1;
            var next = _active + step;
            while (next >= 0 && next < Rows.Count && Rows[next].Kind == PickerRowKind.Header)
            {
                next += step;
            }

            if (next >= 0 && next <= Last)
            {
                Activate(next);
                ScrollToActive();
            }
        }
        else if (e.Key == "Enter" && _active >= 0 && _active <= Last)
        {
            e.PreventDefault();
            if (_active == Rows.Count)
            {
                FooterPicked?.Invoke();
            }
            else
            {
                Picked?.Invoke(_active);
            }
        }
    }

    private void Activate(int index)
    {
        if (_active != index)
        {
            _active = index;
            Invalidate();
        }
    }

    // The nearest line that can be picked.
    private int Settle(int index)
    {
        index = Math.Clamp(index, Rows.Count == 0 ? -1 : 0, Math.Max(0, Last));
        if (index < 0)
        {
            return index;
        }

        while (index < Last && index < Rows.Count && Rows[index].Kind == PickerRowKind.Header)
        {
            index++;
        }

        return index;
    }

    // From the known heights: the row may not exist as an element right now.
    private void ScrollToActive()
    {
        if (_active >= Rows.Count)
        {
            return;
        }

        var top = Rows.Take(_active).Sum(r => r.Kind == PickerRowKind.Header ? HeaderHeight : RowHeight);
        // The header stays visible above its first row.
        var from = _active == 1 && Rows[0].Kind == PickerRowKind.Header ? 0 : top;
        var scroll = _wheel.Controller;
        if (from < scroll.OffsetY)
        {
            scroll.JumpTo(0, from);
        }
        else if (top + RowHeight > scroll.OffsetY + scroll.ViewportSize.Height)
        {
            scroll.JumpTo(0, top + RowHeight - scroll.ViewportSize.Height);
        }
    }

    /// <summary>One line of text with every case-insensitive match of the query marked.</summary>
    private Span Marked(string text)
    {
        var line = new Span { Class = "mk-line" };
        var f = Query.Trim();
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
}
