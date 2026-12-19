using AwAUI.Platform;
using Borderless.App.Helpers;
using Borderless.App.Models;

namespace Borderless.Tests;

public class HotkeyTextTests
{
    [Theory]
    [InlineData("Ctrl+Alt+N", "Ctrl+Alt+N")]
    [InlineData("alt + ctrl + n", "Ctrl+Alt+N")]
    [InlineData("Win+Shift+5", "Shift+Win+5")]
    [InlineData("Ctrl+F13", "Ctrl+F13")]
    [InlineData("Ctrl+Left", "Ctrl+Left")]
    [InlineData("Ctrl+PageUp", "Ctrl+PageUp")]
    // Not usable: empty, no Ctrl/Alt/Win, modifiers only, unknown parts.
    [InlineData("", "")]
    [InlineData(null, "")]
    [InlineData("N", "")]
    [InlineData("Shift+N", "")]
    [InlineData("Ctrl+Alt", "")]
    [InlineData("Ctrl+", "")]
    [InlineData("Ctrl+Nope", "")]
    [InlineData("Foo+N", "")]
    public void ParseAndFormat(string? text, string expected) =>
        Assert.Equal(expected, HotkeyText.Format(HotkeyText.Parse(text)));

    [Fact]
    public void DefaultsAreOffAndUsable()
    {
        var settings = new AppSettings();
        Assert.False(settings.HotkeysEnabled);
        foreach (var keys in new[] { settings.HotkeyAddRule, settings.HotkeyBorderless, settings.HotkeyCursorLock, settings.HotkeyGameVolume })
        {
            Assert.Equal(keys, HotkeyText.Format(HotkeyText.Parse(keys)));
            Assert.NotEmpty(keys);
        }
    }

    [Theory]
    [InlineData(PhysicalKey.KeyN, 'N', KeyModifiers.Control, "Ctrl+N")]
    // The layout decides the letter: the Y position on a German keyboard is Z, M on AZERTY sits on the semicolon position.
    [InlineData(PhysicalKey.KeyY, 'Z', KeyModifiers.Control, "Ctrl+Z")]
    [InlineData(PhysicalKey.Semicolon, 'M', KeyModifiers.Control, "Ctrl+M")]
    [InlineData(PhysicalKey.KeyM, null, KeyModifiers.Control, "")]
    [InlineData(PhysicalKey.Digit5, null, KeyModifiers.Alt, "Alt+5")]
    // Ctrl+Alt+E types a character on many layouts and then arrives as AltGr.
    [InlineData(PhysicalKey.KeyE, 'E', KeyModifiers.AltGraph, "Ctrl+Alt+E")]
    [InlineData(PhysicalKey.F4, null, KeyModifiers.Alt, "")]
    [InlineData(PhysicalKey.F4, null, KeyModifiers.Control | KeyModifiers.Alt, "Ctrl+Alt+F4")]
    [InlineData(PhysicalKey.ControlLeft, null, KeyModifiers.Control, "")]
    public void FromKey(PhysicalKey key, char? letter, KeyModifiers modifiers, string expected) =>
        Assert.Equal(expected, HotkeyText.Format(HotkeyText.FromKey(key, letter, modifiers)));
}
