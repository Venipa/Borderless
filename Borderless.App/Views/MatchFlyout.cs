using AwAUI.Controls;
using AwAUI.Controls.Primitives;
using AwAUI.UI;

namespace Borderless.App.Views;

/// <summary>
/// AwAUI's Flyout, plus two things it can't do: focus stays on the trigger when it opens (no field gets its text
/// selected), and <see cref="EscapeInside"/> can use Escape first, e.g. to close an app list inside.
/// </summary>
public sealed partial class MatchFlyout : ContentControl
{
    public Node? Trigger { get; set; }

    public string? AriaLabel { get; set; }

    public bool IsOpen { get; set; }

    public Action<bool>? IsOpenChanged { get; set; }

    /// <summary>True when something inside took the Escape, so the flyout stays open.</summary>
    public Func<bool>? EscapeInside { get; set; }

    // AwAUI generates these for .awaui components only; without them a re-render keeps the first IsOpen.
    protected override bool PropsEqual(Component other) => false;

    protected override void AdoptProps(Component other)
    {
        base.AdoptProps(other);
        if (other is MatchFlyout next)
        {
            (Trigger, AriaLabel, IsOpen, IsOpenChanged, EscapeInside) = (next.Trigger, next.AriaLabel, next.IsOpen, next.IsOpenChanged, next.EscapeInside);
        }
    }

    protected override Node BuildTemplate()
    {
        var label = new AttributeDictionary { ["aria-label"] = AriaLabel };
        return Apply(new Div
        {
            Children =
            [
                new Popover.Root
                {
                    Open = IsOpen,
                    OnOpenChange = IsOpenChanged,
                    Children =
                    [
                        new Popover.Trigger { Class = "aw-button aw-flyout-trigger", Attributes = label, Children = Trigger is null ? [] : [Trigger] },
                        new Popover.Portal
                        {
                            Children =
                            [
                                new Popover.Content
                                {
                                    Class = "aw-flyout-content",
                                    Attributes = new AttributeDictionary { ["aria-label"] = AriaLabel },
                                    Side = Side.Bottom,
                                    Align = PopperAlign.Start,
                                    SideOffset = 4,
                                    CollisionPadding = 8,
                                    OnOpenAutoFocus = e => e.PreventDefault(),
                                    OnEscapeKeyDown = e =>
                                    {
                                        if (EscapeInside?.Invoke() == true)
                                        {
                                            e.PreventDefault();
                                            // The shell would take the same key as "leave the page".
                                            (e.OriginalEvent as KeyEvent)?.PreventDefault();
                                        }
                                    },
                                    Children = BuildContent(),
                                },
                            ],
                        },
                    ],
                },
            ],
        }, "aw-flyout match-flyout");
    }
}
