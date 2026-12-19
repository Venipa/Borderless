using AwAUI.Platform;
using AwAUI.UI;
using Borderless.App.Localization;
using Borderless.App.Models;
using Borderless.App.Native;
using Borderless.App.ViewModels;

namespace Borderless.App.Views;

/// <summary>One global hotkey: its action and a key box that records a new combination when clicked.</summary>
public partial class HotkeyRow
{
    private IDisposable? _refresh;
    private string? _recordProblem;

    public HotkeyAction Hotkey { get; set; }

    private static AppSettingsViewModel S => BorderlessApp.MainViewModel.Settings;

    private string Title => Loc.Get("Hotkey" + Hotkey);

    private bool IsRecording => S.RecordingHotkey == Hotkey;

    private string? Problem =>
        IsRecording ? _recordProblem
        : S.RefusedHotkeys.Contains(Hotkey) ? Loc.Get("HotkeyRefused")
        : null;

    private string KeysText =>
        IsRecording ? Loc.Get("HotkeyRecording")
        : S.GetHotkey(Hotkey) is { } keys ? HotkeyText.Format(keys)
        : Loc.Get("HotkeyNotSet");

    protected override void OnMount()
    {
        // Its parameters never change, so a refresh of the page alone would skip it.
        _refresh = UiRefresh.Subscribe(Invalidate);
        if (Root?.Input is { } input)
        {
            input.PreviewKeyDown += OnPreviewKey;
        }
    }

    protected override void OnUnmount()
    {
        _refresh?.Dispose();
        Stop();
        if (Root?.Input is { } input)
        {
            input.PreviewKeyDown -= OnPreviewKey;
        }
    }

    private NodeList Keys()
    {
        if (IsRecording || S.GetHotkey(Hotkey) is null)
        {
            return [new Text(KeysText) { Class = "key-none" }];
        }

        var nodes = new NodeList();
        foreach (var key in KeysText.Split('+'))
        {
            if (nodes.Count > 0)
            {
                nodes.Add(new Text("+") { Class = "key-none" });
            }

            nodes.Add(new Span { Class = "key-cap", Children = [new Text(key)] });
        }

        return nodes;
    }

    private void Start()
    {
        _recordProblem = null;
        S.RecordingHotkey = Hotkey;
    }

    private void Stop()
    {
        if (IsRecording)
        {
            S.RecordingHotkey = null;
        }
    }

    // Before normal dispatch, so recording neither moves focus, presses the button nor leaves the page.
    private void OnPreviewKey(KeyEvent e)
    {
        if (!IsRecording)
        {
            return;
        }

        e.PreventDefault();
        e.StopImmediatePropagation();
        if (e.PhysicalKey == PhysicalKey.Escape)
        {
            Stop();
        }
        else if (e.PhysicalKey == PhysicalKey.Backspace)
        {
            S.SetHotkey(Hotkey, null);
            Stop();
        }
        else if (!e.IsRepeat && HotkeyText.FromKey(e.PhysicalKey, PressedLetter(), e.Modifiers) is { } keys)
        {
            Record(keys);
        }
    }

    private void Record(GlobalHotKeyGesture keys)
    {
        _recordProblem =
            !HotkeyText.HasRequiredModifier(keys.Modifiers) ? Loc.Get("HotkeyNeedsModifier")
            : S.FindHotkeyOwner(Hotkey, keys) is { } owner ? Loc.Format("HotkeyDuplicate", Loc.Get("Hotkey" + owner))
            : null;
        if (_recordProblem is null)
        {
            S.SetHotkey(Hotkey, keys);
            Stop();
        }
        else
        {
            Invalidate();
        }
    }

    // The event has the key's position and the typed character (with AltGr already applied), not its virtual key.
    private static char? PressedLetter()
    {
        for (var letter = 'A'; letter <= 'Z'; letter++)
        {
            if (NativeMethods.GetKeyState(letter) < 0)
            {
                return letter;
            }
        }

        return null;
    }
}
