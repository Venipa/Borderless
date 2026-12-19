using AwAUI;
using Borderless.App.Models;
using Borderless.App.Native;

namespace Borderless.Tests;

public class AppChoiceTests
{
    private static ProcessSuggestion Window(string exe, string title) => new() { ExecutableName = exe, WindowTitle = title, Path = @"C:\apps\" + exe };

    private static readonly IReadOnlyList<AppChoice> Apps = AppChoice.Build(
        [@"C:\apps\Spotify.exe", @"D:\other\spotify.EXE", @"C:\apps\brave.exe", @"C:\apps\Borderless.exe"],
        [Window("obs64.exe", "OBS Studio"), Window("brave.exe", "New tab - Brave"), Window("brave.exe", "Second window"), Window("borderless.exe", "Borderless")],
        "Borderless.exe");

    [Fact]
    public void List_HasEachAppOnce_SoundFirst_WithoutBorderless()
    {
        Assert.Equal(["brave.exe", "Spotify.exe", "obs64.exe"], Apps.Select(a => a.Name));
        Assert.Equal([true, true, false], Apps.Select(a => a.HasSound));
        Assert.Equal("New tab - Brave", Apps[0].Title);
    }

    [Fact]
    public void Filter_SearchesNameAndTitle_AndHidesChosen()
    {
        Assert.Equal(["obs64.exe"], AppChoice.Filter(Apps, [], " studio ").Select(a => a.Name));
        Assert.Equal(["Spotify.exe", "obs64.exe"], AppChoice.Filter(Apps, ["BRAVE.exe"], "").Select(a => a.Name));
    }

    [Theory]
    [InlineData("foo", "foo.exe")]
    [InlineData(" Foo.EXE ", "Foo.EXE")]
    [InlineData("\"C:\\My apps\\foo.exe\"", "foo.exe")]
    [InlineData("a|b", null)]
    [InlineData("C:\\apps\\", null)]
    [InlineData("  ", null)]
    public void TypedName_IsAFileName(string typed, string? expected) => Assert.Equal(expected, AppChoice.TypedName(typed));

    [Fact]
    public void Offer_OnlyForAppsThatAreNotListedOrChosen()
    {
        string? Offer(string query, params string[] chosen) => AppChoice.Offer(AppChoice.Filter(Apps, chosen, query), chosen, query);

        Assert.Equal("vlc.exe", Offer("vlc"));
        Assert.Null(Offer("br"));
        Assert.Null(Offer("brave.exe"));
        Assert.Equal("ave.exe", Offer("ave.exe")); // part of brave.exe, but a full file name
        Assert.Null(Offer("spotify", "Spotify.exe"));
        Assert.Null(Offer(""));
    }

    [Fact]
    public void Add_KeepsEachAppOnce()
    {
        Assert.Equal(["a.exe", "b.exe"], AppChoice.Add(["a.exe"], "b.exe"));
        Assert.Equal(["a.exe"], AppChoice.Add(["a.exe"], "A.EXE"));
        Assert.Empty(AppChoice.Add([], ""));
    }

    [Fact]
    public void Icon_IsReadFromAProgram()
    {
        using var icon = AppIcons.Read(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"));
        Assert.Equal(new PixelSize(32, 32), icon!.Size);
        Assert.Null(AppIcons.Read(@"C:\does not exist\foo.exe"));
    }

    [Fact]
    public void IconPixels_UseTheMaskOnlyWithoutAlpha()
    {
        // Two pixels, blue green red alpha; the mask hides the second one.
        byte[] mask = [0, 0, 0, 0, 255, 255, 255, 0];
        Assert.Equal([3, 2, 1, 255, 6, 5, 4, 0], AppIcons.ToRgba([1, 2, 3, 0, 4, 5, 6, 0], mask));
        Assert.Equal([3, 2, 1, 128, 6, 5, 4, 255], AppIcons.ToRgba([1, 2, 3, 128, 4, 5, 6, 255], mask));
    }
}
