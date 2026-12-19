using AwAUI.Controls.Primitives;
using AwAUI.UI;
using Borderless.App.Services;
using Borderless.App.ViewModels;

namespace Borderless.App.Views;

/// <summary>Asks whether a tested mode is fine. It only shows the countdown; the service changes back on its own timer.</summary>
public partial class KeepResolutionDialog
{
    private readonly Ref<Element> _changeBack = new();
    private System.Threading.Timer? _redraw;

    public ModeTest Test { get; set; } = null!;

    private static MainViewModel Vm => BorderlessApp.MainViewModel;

    private long MsLeft => Math.Clamp(Test.EndsAt - Environment.TickCount64, 0, DisplayModeService.TestMs);

    protected override void OnMount() => _redraw = new System.Threading.Timer(_ => UiDispatch.Post(Invalidate), null, 250, 250);

    protected override void OnUnmount() => _redraw?.Dispose();

    // Not the first button, so Enter never keeps a mode nobody looked at.
    private void FocusChangeBack(FocusScopeAutoFocusEvent e)
    {
        e.PreventDefault();
        _changeBack.Current?.Children.FirstOrDefault()?.Focus();
    }
}
