namespace Borderless.App.Models;

public sealed class ProcessSuggestion
{
    public required string WindowTitle { get; init; }

    public required string ExecutableName { get; init; }

    /// <summary>Full path, for the icon; null when Windows does not tell.</summary>
    public string? Path { get; init; }

    public string DisplayText => $"{WindowTitle}, {ExecutableName}";

    public override string ToString() => DisplayText;
}
