using AwAUI.UI;

namespace Borderless.App.Views;

/// <summary>Settings row: title, optional description / info tip, toggle on the right. Clicking the row toggles.</summary>
public partial class SwitchOptionRow
{
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string? InfoTip { get; set; }
    public bool IsChecked { get; set; }
    public bool IsEnabled { get; set; } = true;
    public Action<bool>? IsCheckedChanged { get; set; }

    private void Toggle()
    {
        if (IsEnabled)
        {
            IsCheckedChanged?.Invoke(!IsChecked);
        }
    }

    // The switch and the info icon must not also trigger the row click.
    private static void Swallow(PointerEvent e) => e.StopPropagation();
}
