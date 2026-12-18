using AwAUI;
using AwAUI.Controls;
using AwAUI.Controls.Primitives;
using AwAUI.Platform;
using AwAUI.Svg;
using AwAUI.UI;
using Borderless.App.Models;
using Borderless.App.ViewModels;

namespace Borderless.App.Views;

public partial class Shell
{
    private const int EditorCloseMs = 180;

    private readonly State<bool> _paneOpen = new(true);
    private IDisposable? _refresh;
    private bool _wasEditorOpen;

    private static MainViewModel Vm => BorderlessApp.MainViewModel;

    private Window? CurrentWindow => Root?.Host?.TopLevel;

    protected override void OnMount()
    {
        _refresh = UiRefresh.Subscribe(OnModelChanged);
    }

    protected override void OnUnmount() => _refresh?.Dispose();

    private void OnModelChanged()
    {
        // Slide-out: keep the editor mounted for the close animation, then drop it.
        if (_wasEditorOpen && !Vm.IsEditorOpen && Vm.Editor is not null)
        {
            _ = ClearEditorLaterAsync();
        }

        _wasEditorOpen = Vm.IsEditorOpen;
        Invalidate();
    }

    private static async Task ClearEditorLaterAsync()
    {
        await Task.Delay(EditorCloseMs).ConfigureAwait(false);
        UiDispatch.Post(() =>
        {
            if (!Vm.IsEditorOpen)
            {
                Vm.ClearEditor();
            }
        });
    }

    private Node NavItem(AppSection section, SvgDocument icon, string label)
    {
        var active = Vm.CurrentSection == section;
        var children = new List<Node> { new Svg(icon) { Class = "ico" } };
        if (_paneOpen.Value)
        {
            children.Add(new Text(label) { Class = "nav-label" });
        }

        var item = new Div
        {
            Class = active ? "nav-item active" : "nav-item",
            Role = Role.Button,
            AriaLabel = label,
            OnClick = _ => Vm.Navigate(section),
            Children = [.. children],
        };
        return _paneOpen.Value ? item : new ToolTip { Content = label, Side = Side.Right, Children = [item] };
    }

    private void TogglePane() => _paneOpen.Value = !_paneOpen.Value;

    private static void OpenUpdateDialog() => _ = Vm.Settings.ShowPendingUpdateDialogAsync();

    private void OnDragStart(PointerEvent e)
    {
        if (e.Button == PointerButtons.Left)
        {
            CurrentWindow?.BeginDragMove();
        }
    }

    private void Minimize() => CurrentWindow?.Minimize();

    private void ToggleMaximize() => CurrentWindow?.ToggleMaximize();

    private static void CloseWindow() => BorderlessApp.CloseMainWindow();
}
