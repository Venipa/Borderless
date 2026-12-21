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
    private readonly State<bool> _paneOpen = new(true);
    private IDisposable? _refresh;
    private bool _wasEditorOpen;

    private static MainViewModel Vm => BorderlessApp.MainViewModel;

    private Window? CurrentWindow => Root?.Host?.TopLevel;

    protected override void OnMount()
    {
        _refresh = UiRefresh.Subscribe(OnModelChanged);
        if (Root?.Input is { } input)
        {
            input.PreviewKeyDown += OnPreviewKey;
            input.PreviewPointerDown += OnPreviewPointer;
        }
    }

    protected override void OnUnmount()
    {
        _refresh?.Dispose();
        if (Root?.Input is { } input)
        {
            input.PreviewKeyDown -= OnPreviewKey;
            input.PreviewPointerDown -= OnPreviewPointer;
        }
    }

    // With nothing focused, keys go to the root element and never bubble through the shell.
    private void OnPreviewKey(KeyEvent e)
    {
        if (e.Target == Root?.RootElement)
        {
            OnKey(e);
        }
    }

    /// <summary>Escape changes a tested resolution back, or leaves a dialog or the rule page; Alt+Left/Right step through page history.</summary>
    private static void OnKey(KeyEvent e)
    {
        if (e.DefaultPrevented)
        {
            return;
        }

        if (Vm.DisplayModes.Test is not null)
        {
            if (e.Key == "Escape")
            {
                e.PreventDefault();
                Vm.EndTest(keep: false);
            }

            return;
        }

        var alt = e.Modifiers == KeyModifiers.Alt;
        if (e.Key == "Escape" && Vm.Prompt is not null)
        {
            Vm.DismissPrompt();
        }
        else if (e.Key == "Escape" && Vm.Editor is { IsMatchOpen: true } open)
        {
            open.IsMatchOpen = false;
        }
        else if (e.Key == "Escape" && Vm.Editor is not null)
        {
            Vm.LeaveEditor();
        }
        else if (alt && e.Key == "ArrowLeft")
        {
            Vm.GoBack();
        }
        else if (alt && e.Key == "ArrowRight")
        {
            Vm.GoForward();
        }
        else
        {
            return;
        }

        e.PreventDefault();
    }

    // Mouse back/forward buttons, wherever the pointer is.
    private static void OnPreviewPointer(PointerEvent e)
    {
        if (Vm.DisplayModes.Test is not null)
        {
            return;
        }

        if (e.Button == PointerButtons.X1)
        {
            Vm.GoBack();
        }
        else if (e.Button == PointerButtons.X2)
        {
            Vm.GoForward();
        }
    }

    private void OnModelChanged()
    {
        // Leaving the editor plays the list's back transition instead of its first-load row stagger.
        if (_wasEditorOpen && !Vm.IsEditorOpen)
        {
            RulesPage.BackFromEditor = true;
        }

        _wasEditorOpen = Vm.IsEditorOpen;
        Invalidate();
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
