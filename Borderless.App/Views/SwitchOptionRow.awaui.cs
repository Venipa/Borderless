using AwAUI.Svg;
using AwAUI.UI;

namespace Borderless.App.Views;

/// <summary>Switch row: icon, title, optional description, On/Off text and the switch. Clicking the row toggles.</summary>
public partial class SwitchOptionRow
{
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public SvgDocument? Icon { get; set; }
    /// <summary>For narrow places: no On/Off text, and the description stays on one line.</summary>
    public bool Compact { get; set; }
    public bool IsChecked { get; set; }
    public bool IsEnabled { get; set; } = true;
    public Action<bool>? IsCheckedChanged { get; set; }

    private string RowClass => "sor" + (IsEnabled ? "" : " sor-disabled") + (Compact ? " sor-compact" : "");

    private void Toggle()
    {
        if (IsEnabled)
        {
            IsCheckedChanged?.Invoke(!IsChecked);
        }
    }

    // The switch must not also trigger the row click.
    private static void Swallow(PointerEvent e) => e.StopPropagation();
}
