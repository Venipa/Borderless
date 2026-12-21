namespace Borderless.App.Models;

/// <summary>How a rule's window title is compared with a window's title.</summary>
public enum TitleMode
{
    Exact = 0,
    StartsWith = 1,
    Regex = 2,
    Contains = 3,
}
