using AwAUI.UI;
using Borderless.App.Localization;
using ControlsButton = AwAUI.Controls.Button;

namespace Borderless.App.Views;

/// <summary>
/// Error boundary for one panel: a crash shows an inline error with Retry instead of killing the window.
/// Key it (e.g. by section) so navigation resets it.
/// </summary>
public sealed class Guarded : Component
{
    public NodeList? Children { get; set; }

    protected override Node Build()
    {
        ErrorBoundary? boundary = null;
        boundary = new ErrorBoundary
        {
            Children = Children,
            OnError = ex => Console.Error.WriteLine($"[Borderless] view error: {ex}"),
            Fallback = ex => new Div
            {
                Class = "guard-error",
                Children =
                [
                    new Text(Loc.Get("ViewErrorTitle")) { Class = "section-label" },
                    new Text(ex.Message) { Class = "muted" },
                    new ControlsButton
                    {
                        Class = "guard-retry",
                        OnClick = _ => boundary?.Reset(),
                        Children = [new Text(Loc.Get("ViewErrorRetry"))],
                    },
                ],
            },
        };
        return boundary;
    }
}
