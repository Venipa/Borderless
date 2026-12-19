using AwAUI.Platform;
using Borderless.App.Models;

namespace Borderless.App.Services;

/// <summary>Registers the global hotkeys. UI thread only; presses arrive there through AwAUI's message window.</summary>
internal sealed class HotkeyService(GlobalHotKeyService system, Action<HotkeyAction> pressed) : IDisposable
{
    private readonly List<GlobalHotKeyRegistration> _active = [];

    /// <summary>Replaces what is registered; returns the actions whose combination Windows refused.</summary>
    public HashSet<HotkeyAction> Apply(IEnumerable<(HotkeyAction Action, GlobalHotKeyGesture Keys)> hotkeys)
    {
        Dispose();
        var refused = new HashSet<HotkeyAction>();
        foreach (var (action, keys) in hotkeys)
        {
            if (system.Register(keys, () => pressed(action)) is { } registration)
            {
                _active.Add(registration);
            }
            else
            {
                refused.Add(action);
            }
        }

        return refused;
    }

    public void Dispose()
    {
        foreach (var registration in _active)
        {
            registration.Dispose();
        }

        _active.Clear();
    }
}
