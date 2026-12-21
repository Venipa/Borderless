using System.Text;
using Borderless.App.Services;

namespace Borderless.Tests;

public class GameLibraryTests
{
    [Fact]
    public void ReadsSteamLibrariesAndManifests()
    {
        const string vdf = """
            "libraryfolders"
            {
                "0"
                {
                    "path"		"C:\\Program Files (x86)\\Steam"
                    "apps" { "228980" "1" }
                }
                "1"
                {
                    "path"		"E:\\SteamLibrary"
                }
            }
            """;
        Assert.Equal([@"C:\Program Files (x86)\Steam", @"E:\SteamLibrary"], GameLibrary.SteamLibraries(vdf));

        const string acf = """
            "AppState"
            {
                "appid"		"1245620"
                "name"		"ELDEN RING"
                "installdir"		"ELDEN RING"
                "LastPlayed"		"1734000000"
                "UserConfig"
                {
                    "name"		"other"
                }
            }
            """;
        var values = GameLibrary.VdfValues(acf);
        Assert.Equal(("1245620", "ELDEN RING", "1734000000"), (values["appid"], values["name"], values["lastplayed"]));
        Assert.True(GameLibrary.IsSteamTool("228980", "Steamworks Common Redistributables"));
        Assert.False(GameLibrary.IsSteamTool("1245620", "ELDEN RING"));
    }

    [Fact]
    public void ReadsXboxAndEaFiles()
    {
        var root = Encoding.ASCII.GetBytes("RGBX").Concat(new byte[] { 1, 0, 0, 0 }).Concat(Encoding.Unicode.GetBytes("XboxGames\0")).ToArray();
        Assert.Equal(28, root.Length);
        Assert.Equal("XboxGames", GameLibrary.GamingRootFolder(root));
        Assert.Null(GameLibrary.GamingRootFolder([1, 2, 3, 4, 5, 6, 7, 8, 9, 10]));

        Assert.Equal(("Forza Horizon 5", "ForzaHorizon5.exe"), GameLibrary.XboxConfig("""<Game><ExecutableList><Executable Name="ForzaHorizon5.exe" Id="Game" /></ExecutableList><ShellVisuals DefaultDisplayName="Forza Horizon 5" /></Game>"""));
        Assert.Null(GameLibrary.XboxConfig("""<ShellVisuals DefaultDisplayName="ms-resource:Title" />""").Title);

        Assert.Equal(@"E:\EA Games\", GameLibrary.IniValue("user.locale=en_US\r\nuser.downloadinplacedir=E:\\EA Games\\\r\n".Replace(@"\\", @"\"), "user.downloadinplacedir"));
    }

    [Fact]
    public void EpicManifestsOnlyCountGames()
    {
        var game = GameLibrary.EpicItem("""{"DisplayName":"Hades","InstallLocation":"D:\\Epic\\Hades","LaunchExecutable":"x64\\Hades.exe","AppCategories":["public","games","applications"]}""");
        Assert.Equal(("Hades", @"D:\Epic\Hades", @"x64\Hades.exe"), game);
        Assert.Null(GameLibrary.EpicItem("""{"DisplayName":"Unreal Engine","InstallLocation":"D:\\UE","AppCategories":["engines"]}"""));
    }

    [Fact]
    public void PicksTheGameProgramOverHelpers()
    {
        (string, long)[] files =
        [
            (@"D:\G\unins000.exe", 9_000_000),
            (@"D:\G\UnityCrashHandler64.exe", 2_000_000),
            (@"D:\G\Launcher.exe", 1_000_000),
            (@"D:\G\Hollow Knight.exe", 600_000),
            (@"D:\G\redist\vc_redist.x64.exe", 25_000_000),
        ];
        Assert.Equal(@"D:\G\Hollow Knight.exe", GameLibrary.PickExe("Hollow Knight", files));
        // No name match: the biggest program that is not a helper.
        Assert.Equal(@"D:\G\Launcher.exe", GameLibrary.PickExe("Something Else", files.Where(f => f.Item1 != @"D:\G\Hollow Knight.exe")));
        Assert.Null(GameLibrary.PickExe("X", []));
    }

    [Fact]
    public void LastPlayedReadsAsDaysThenADate()
    {
        var now = new DateTime(2026, 12, 21, 10, 0, 0);
        Assert.Equal(Borderless.App.Localization.Loc.Get("GamesPlayedToday"), Borderless.App.Views.GamesPage.Played(now.AddHours(-9), now));
        Assert.Equal(Borderless.App.Localization.Loc.Get("GamesPlayedYesterday"), Borderless.App.Views.GamesPage.Played(now.AddHours(-11), now));
        Assert.Equal(Borderless.App.Localization.Loc.Format("GamesPlayedDays", 6), Borderless.App.Views.GamesPage.Played(now.AddDays(-6), now));
        Assert.DoesNotContain("ago", Borderless.App.Views.GamesPage.Played(now.AddDays(-30), now));
    }

    [Fact]
    public void GameFolderSkipsEngineFolders()
    {
        Assert.Equal(@"D:\Games\Foo", GameLibrary.GameFolder(@"D:\Games\Foo\Foo\Binaries\Win64\Foo-Win64-Shipping.exe"));
        Assert.Equal(@"D:\Games\Bar", GameLibrary.GameFolder(@"D:\Games\Bar\bin\x64\bar.exe"));
        Assert.Equal(@"D:\Games\Baz", GameLibrary.GameFolder(@"D:\Games\Baz\baz.exe"));
    }
}
