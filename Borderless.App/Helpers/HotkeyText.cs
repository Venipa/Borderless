using AwAUI.Platform;

namespace Borderless.App.Helpers;

/// <summary>Key combinations as text ("Ctrl+Alt+N"), as stored in settings.json and shown in the key boxes.</summary>
internal static class HotkeyText
{
    private static readonly (KeyModifiers Flag, string Name)[] Modifiers =
        [(KeyModifiers.Control, "Ctrl"), (KeyModifiers.Alt, "Alt"), (KeyModifiers.Shift, "Shift"), (KeyModifiers.Meta, "Win")];

    private static readonly PhysicalKey[] Keys = Enum.GetValues<PhysicalKey>().Where(IsUsable).ToArray();

    public static string Format(GlobalHotKeyGesture? gesture) =>
        gesture is { } g ? string.Join('+', Modifiers.Where(m => g.Modifiers.HasFlag(m.Flag)).Select(m => m.Name).Append(Name(g.Key))) : string.Empty;

    /// <summary>Null for empty, unknown or modifier-less text.</summary>
    public static GlobalHotKeyGesture? Parse(string? text)
    {
        var parts = (text ?? string.Empty).Split('+', StringSplitOptions.TrimEntries);
        var modifiers = KeyModifiers.None;
        foreach (var part in parts[..^1])
        {
            var known = Array.Find(Modifiers, m => m.Name.Equals(part, StringComparison.OrdinalIgnoreCase));
            if (known.Name is null)
            {
                return null;
            }

            modifiers |= known.Flag;
        }

        var key = Array.Find(Keys, k => Name(k).Equals(parts[^1], StringComparison.OrdinalIgnoreCase));
        return key != PhysicalKey.Unknown && HasRequiredModifier(modifiers) ? new GlobalHotKeyGesture(key, modifiers) : null;
    }

    /// <summary>
    /// The combination for a pressed key, or null when the key cannot be used. <paramref name="letter"/> is the letter the
    /// keyboard layout puts on that key: Windows registers letters by layout, not by position.
    /// </summary>
    public static GlobalHotKeyGesture? FromKey(PhysicalKey key, char? letter, KeyModifiers modifiers)
    {
        // On layouts with AltGr, Ctrl+Alt plus some letters arrives as AltGr.
        if (modifiers.HasFlag(KeyModifiers.AltGraph))
        {
            modifiers = (modifiers & ~KeyModifiers.AltGraph) | KeyModifiers.Control | KeyModifiers.Alt;
        }

        if (IsLetter(key) || !IsUsable(key))
        {
            if (letter is not (>= 'A' and <= 'Z'))
            {
                return null;
            }

            key = (PhysicalKey)((int)PhysicalKey.KeyA + letter.Value - 'A');
        }

        // Alt+F4 would close Borderless while it is being recorded, and every other window afterwards would not close.
        return key == PhysicalKey.F4 && modifiers == KeyModifiers.Alt ? null : new GlobalHotKeyGesture(key, modifiers);
    }

    public static bool HasRequiredModifier(KeyModifiers modifiers) =>
        (modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0;

    private static bool IsLetter(PhysicalKey key) => key is >= PhysicalKey.KeyA and <= PhysicalKey.KeyZ;

    private static bool IsUsable(PhysicalKey key) => IsLetter(key) || key is
        (>= PhysicalKey.Digit0 and <= PhysicalKey.Digit9)
        or (>= PhysicalKey.F1 and <= PhysicalKey.F12)
        or (>= PhysicalKey.F13 and <= PhysicalKey.F24)
        or PhysicalKey.Space or PhysicalKey.Enter or PhysicalKey.Tab or PhysicalKey.Insert or PhysicalKey.Delete
        or PhysicalKey.Home or PhysicalKey.End or PhysicalKey.PageUp or PhysicalKey.PageDown
        or PhysicalKey.ArrowLeft or PhysicalKey.ArrowRight or PhysicalKey.ArrowUp or PhysicalKey.ArrowDown
        or PhysicalKey.PrintScreen or PhysicalKey.Pause;

    private static string Name(PhysicalKey key) =>
        key.ToString().Replace("Key", string.Empty).Replace("Digit", string.Empty).Replace("Arrow", string.Empty);
}
