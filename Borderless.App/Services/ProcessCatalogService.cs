using System.IO;
using Borderless.App.Models;
using Borderless.App.Native;

namespace Borderless.App.Services;

/// <summary>
/// Snapshots visible processes for typeahead suggestions (background-thread safe).
/// </summary>
public sealed class ProcessCatalogService
{
    private readonly string? _ownExecutableName = Path.GetFileName(Environment.ProcessPath);

    public Task<IReadOnlyList<ProcessSuggestion>> GetRunningProcessesAsync(
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() => GetRunningProcesses(cancellationToken), cancellationToken);
    }

    /// <summary>One pass over the open windows; a process counts with its main window (the topmost visible one without an owner).</summary>
    public IReadOnlyList<ProcessSuggestion> GetRunningProcesses(
        CancellationToken cancellationToken = default)
    {
        var windows = new Dictionary<uint, IntPtr>();
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (NativeMethods.IsWindowVisible(hwnd) && NativeMethods.GetWindow(hwnd, NativeMethods.GwOwner) == IntPtr.Zero)
            {
                NativeMethods.GetWindowThreadProcessId(hwnd, out var processId);
                windows.TryAdd(processId, hwnd);
            }

            return true;
        }, IntPtr.Zero);

        var results = new List<ProcessSuggestion>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (processId, hwnd) in windows)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Same lookup the rule engine matches against, so a picked process always matches.
            var title = NativeMethods.ReadTitle(hwnd).Trim();
            if (title.Length > 0
                && NativeMethods.TryGetProcessPath((int)processId) is { } path
                && Path.GetFileName(path) is { Length: > 0 } executableName
                && !string.Equals(executableName, _ownExecutableName, StringComparison.OrdinalIgnoreCase)
                && seen.Add($"{executableName}|{title}"))
            {
                results.Add(new ProcessSuggestion { WindowTitle = title, ExecutableName = executableName, Path = path });
            }
        }

        results.Sort(static (left, right) =>
        {
            var exe = string.Compare(left.ExecutableName, right.ExecutableName, StringComparison.OrdinalIgnoreCase);
            return exe != 0
                ? exe
                : string.Compare(left.WindowTitle, right.WindowTitle, StringComparison.OrdinalIgnoreCase);
        });

        return results;
    }
}
