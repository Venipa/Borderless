using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Borderless.App.Services;

public enum GameStore
{
    Steam,
    Xbox,
    EA,
    Epic,
    GOG,
    Ubisoft,
    Other,
}

/// <param name="Exe">Full path of the game's program, null when none was found.</param>
/// <param name="Art">Tall box art on disk (Steam only), else null.</param>
public sealed record InstalledGame(string Name, GameStore Store, string Folder, string? Exe, string? Art, DateTime? LastPlayed);

/// <summary>Installed games, read from the launchers' own files and registry keys. Never writes anything.</summary>
internal static partial class GameLibrary
{
    // Programs in a game folder that are never the game itself.
    [GeneratedRegex(@"unins|setup|install|crash|report|redist|prereq|dxsetup|directx|dotnet|helper|update|cleanup|anticheat|easyanticheat|battleye|vc_?redist|touchup|cefprocess|webhelper", RegexOptions.IgnoreCase)]
    private static partial Regex NotTheGame();

    [GeneratedRegex(@"^\s*""(\w+)""\s+""((?:[^""\\]|\\.)*)""", RegexOptions.Multiline)]
    private static partial Regex VdfPair();

    [GeneratedRegex(@"unreal|bootstrap|launcher|^(game|client|data|bin|app|win64)$", RegexOptions.IgnoreCase)]
    private static partial Regex PoorName();

    // Launchers that Windows lists in its game list too.
    private static readonly HashSet<string> Launchers = new(StringComparer.OrdinalIgnoreCase)
    {
        "steam.exe", "steamwebhelper.exe", "EpicGamesLauncher.exe", "EADesktop.exe", "GalaxyClient.exe", "upc.exe",
        "UbisoftConnect.exe", "RiotClientServices.exe", "Battle.net.exe", "XboxPcApp.exe",
    };

    public static List<InstalledGame> Scan()
    {
        var seen = WindowsGameList();
        var games = new List<InstalledGame>();
        Add(games, () => Steam(seen));
        Add(games, () => Xbox());
        Add(games, () => Ea(seen));
        Add(games, () => Epic(seen));
        Add(games, () => Gog(seen));
        Add(games, () => Ubisoft(seen));
        Add(games, () => OtherGames(seen, games));
        return games
            .GroupBy(g => g.Folder.TrimEnd('\\'), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();
    }

    // A broken or half-removed launcher must not hide the games of the others.
    private static void Add(List<InstalledGame> games, Func<IEnumerable<InstalledGame>> source)
    {
        try
        {
            games.AddRange(source().ToList());
        }
        catch (Exception e)
        {
            Debug.WriteLine($"[Borderless] game source skipped: {e.Message}");
        }
    }

    private static IEnumerable<InstalledGame> Steam(List<string> seen)
    {
        if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is not string path || !Directory.Exists(path))
        {
            yield break;
        }

        var steam = Path.GetFullPath(path);
        var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
        var libraries = (File.Exists(vdf) ? SteamLibraries(File.ReadAllText(vdf)) : [])
            .Append(steam)
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var library in libraries)
        {
            var apps = Path.Combine(library, "steamapps");
            if (!Directory.Exists(apps))
            {
                continue;
            }

            foreach (var manifest in Directory.EnumerateFiles(apps, "appmanifest_*.acf"))
            {
                var values = VdfValues(File.ReadAllText(manifest));
                if (!values.TryGetValue("appid", out var appId) || !values.TryGetValue("name", out var name)
                    || !values.TryGetValue("installdir", out var dir) || IsSteamTool(appId, name))
                {
                    continue;
                }

                var folder = Path.Combine(apps, "common", dir);
                if (!Directory.Exists(folder))
                {
                    continue;
                }

                DateTime? lastPlayed = values.TryGetValue("LastPlayed", out var last) && long.TryParse(last, out var seconds) && seconds > 0
                    ? DateTimeOffset.FromUnixTimeSeconds(seconds).LocalDateTime
                    : null;
                yield return new InstalledGame(name, GameStore.Steam, folder, FindExe(folder, name, seen), SteamArt(steam, appId), lastPlayed);
            }
        }
    }

    internal static bool IsSteamTool(string appId, string name) =>
        appId == "228980"
        || name.StartsWith("Steamworks", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("Proton", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("Steam Linux Runtime", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("SteamVR", StringComparison.OrdinalIgnoreCase);

    /// <summary>Library folders listed in Steam's libraryfolders.vdf.</summary>
    internal static IEnumerable<string> SteamLibraries(string vdf) =>
        VdfPair().Matches(vdf).Where(m => m.Groups[1].Value.Equals("path", StringComparison.OrdinalIgnoreCase)).Select(m => Unescape(m.Groups[2].Value));

    /// <summary>"key" "value" pairs of a Steam .acf/.vdf file; the first one of each key wins, so top level beats nested blocks.</summary>
    internal static Dictionary<string, string> VdfValues(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in VdfPair().Matches(text))
        {
            values.TryAdd(m.Groups[1].Value, Unescape(m.Groups[2].Value));
        }

        return values;
    }

    private static string Unescape(string value) => value.Replace(@"\\", @"\").Replace("\\\"", "\"");

    // Older Steam: flat file names. Newer: a folder per game, with library_capsule.jpg one hashed folder deeper.
    private static string? SteamArt(string steam, string appId)
    {
        var cache = Path.Combine(steam, "appcache", "librarycache");
        var flat = Path.Combine(cache, appId + "_library_600x900.jpg");
        if (File.Exists(flat))
        {
            return flat;
        }

        var folder = Path.Combine(cache, appId);
        if (!Directory.Exists(folder))
        {
            return null;
        }

        var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 2 };
        return Directory.EnumerateFiles(folder, "library_600x900*.jpg", options).FirstOrDefault()
            ?? Directory.EnumerateFiles(folder, "library_capsule.jpg", options).FirstOrDefault();
    }

    private static IEnumerable<InstalledGame> Xbox()
    {
        foreach (var drive in DriveInfo.GetDrives().Where(d => d is { IsReady: true, DriveType: DriveType.Fixed }))
        {
            var marker = Path.Combine(drive.RootDirectory.FullName, ".GamingRoot");
            if (!File.Exists(marker) || GamingRootFolder(File.ReadAllBytes(marker)) is not { } name)
            {
                continue;
            }

            var root = Path.Combine(drive.RootDirectory.FullName, name);
            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (var folder in Directory.EnumerateDirectories(root))
            {
                var content = Path.Combine(folder, "Content");
                var config = Path.Combine(content, "MicrosoftGame.config");
                if (!File.Exists(config))
                {
                    continue;
                }

                var (title, exe) = XboxConfig(File.ReadAllText(config));
                var exePath = exe is null ? null : Path.Combine(content, exe);
                yield return new InstalledGame(title ?? Path.GetFileName(folder), GameStore.Xbox, folder, File.Exists(exePath) ? exePath : null, null, null);
            }
        }
    }

    /// <summary>The games folder name in a drive's .GamingRoot file: "RGBX", 4 bytes, then a UTF-16 name.</summary>
    internal static string? GamingRootFolder(byte[] data)
    {
        if (data.Length <= 8 || Encoding.ASCII.GetString(data, 0, 4) != "RGBX")
        {
            return null;
        }

        var name = Encoding.Unicode.GetString(data, 8, (data.Length - 8) & ~1).TrimEnd('\0');
        return name.Length > 0 && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 ? name : null;
    }

    /// <summary>Display name (null when it is a resource id) and the first program of a MicrosoftGame.config.</summary>
    internal static (string? Title, string? Exe) XboxConfig(string xml)
    {
        var title = Regex.Match(xml, @"DefaultDisplayName=""([^""]+)""").Groups[1].Value;
        var exe = Regex.Match(xml, @"<Executable\b[^>]*\bName=""([^""]+)""").Groups[1].Value;
        return (title.Length == 0 || title.StartsWith("ms-resource", StringComparison.OrdinalIgnoreCase) ? null : title, exe.Length == 0 ? null : exe);
    }

    private static IEnumerable<InstalledGame> Ea(List<string> seen)
    {
        var settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Electronic Arts", "EA Desktop");
        if (!Directory.Exists(settings))
        {
            yield break;
        }

        var roots = Directory.EnumerateFiles(settings, "user_*.ini")
            .Select(f => IniValue(File.ReadAllText(f), "user.downloadinplacedir"))
            .OfType<string>()
            .Where(Directory.Exists)
            .Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots)
        {
            foreach (var folder in Directory.EnumerateDirectories(root))
            {
                var name = Path.GetFileName(folder);
                if (FindExe(folder, name, seen) is { } exe)
                {
                    yield return new InstalledGame(name, GameStore.EA, folder, exe, null, null);
                }
            }
        }
    }

    internal static string? IniValue(string ini, string key) =>
        ini.Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase))
            .Select(l => l[(key.Length + 1)..].Trim())
            .FirstOrDefault(v => v.Length > 0);

    private static IEnumerable<InstalledGame> Epic(List<string> seen)
    {
        var manifests = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic", "EpicGamesLauncher", "Data", "Manifests");
        if (!Directory.Exists(manifests))
        {
            yield break;
        }

        foreach (var file in Directory.EnumerateFiles(manifests, "*.item"))
        {
            if (EpicItem(File.ReadAllText(file)) is not var (name, folder, exe) || !Directory.Exists(folder))
            {
                continue;
            }

            var exePath = exe is null ? null : Path.Combine(folder, exe);
            yield return new InstalledGame(name, GameStore.Epic, folder, File.Exists(exePath) ? exePath : FindExe(folder, name, seen), null, null);
        }
    }

    /// <summary>Name, folder and program of an Epic manifest; null for apps that are not games (the engine, tools).</summary>
    internal static (string Name, string Folder, string? Exe)? EpicItem(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var isGame = root.TryGetProperty("AppCategories", out var categories) && categories.ValueKind == JsonValueKind.Array
            && categories.EnumerateArray().Any(c => c.GetString() == "games");
        return isGame && root.TryGetProperty("DisplayName", out var name) && root.TryGetProperty("InstallLocation", out var folder)
            ? (name.GetString() ?? "", folder.GetString() ?? "", root.TryGetProperty("LaunchExecutable", out var exe) ? exe.GetString() : null)
            : null;
    }

    private static IEnumerable<InstalledGame> Gog(List<string> seen)
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games");
        foreach (var id in key?.GetSubKeyNames() ?? [])
        {
            using var game = key!.OpenSubKey(id);
            if (game?.GetValue("path") is string folder && Directory.Exists(folder))
            {
                var name = game.GetValue("gameName") as string ?? Path.GetFileName(folder.TrimEnd('\\'));
                var exe = game.GetValue("exe") as string;
                yield return new InstalledGame(name, GameStore.GOG, folder, File.Exists(exe) ? exe : FindExe(folder, name, seen), null, null);
            }
        }
    }

    private static IEnumerable<InstalledGame> Ubisoft(List<string> seen)
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs");
        foreach (var id in key?.GetSubKeyNames() ?? [])
        {
            using var game = key!.OpenSubKey(id);
            if (game?.GetValue("InstallDir") is string dir && Directory.Exists(dir))
            {
                var folder = Path.GetFullPath(dir).TrimEnd('\\');
                var name = Path.GetFileName(folder);
                yield return new InstalledGame(name, GameStore.Ubisoft, folder, FindExe(folder, name, seen), null, null);
            }
        }
    }

    // Programs Windows itself recognised as games (Game Bar's list). Undocumented, so read defensively.
    private static List<string> WindowsGameList()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children");
        var exes = new List<string>();
        foreach (var id in key?.GetSubKeyNames() ?? [])
        {
            using var child = key!.OpenSubKey(id);
            if (child?.GetValue("MatchedExeFullPath") is string exe && File.Exists(exe) && !Launchers.Contains(Path.GetFileName(exe)))
            {
                exes.Add(exe);
            }
        }

        return exes.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    // Games from Windows' list that no launcher above knows about.
    private static IEnumerable<InstalledGame> OtherGames(List<string> seen, List<InstalledGame> found)
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        foreach (var exe in seen)
        {
            if (IsInside(exe, windows) || found.Any(g => IsInside(exe, g.Folder)))
            {
                continue;
            }

            var folder = GameFolder(exe);
            var info = FileVersionInfo.GetVersionInfo(exe);
            var name = new[] { info.ProductName, info.FileDescription, Path.GetFileName(folder) }
                .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n) && !PoorName().IsMatch(n.Trim()))?.Trim()
                ?? Path.GetFileNameWithoutExtension(exe);
            yield return new InstalledGame(name, GameStore.Other, folder, exe, null, null);
        }
    }

    /// <summary>The folder a game lives in, above engine folders such as Binaries\Win64.</summary>
    internal static string GameFolder(string exe)
    {
        var folder = Path.GetDirectoryName(exe)!;
        string[] engine = ["win64", "win32", "x64", "x86", "bin", "binaries"];
        while (engine.Contains(Path.GetFileName(folder).ToLowerInvariant()) && Path.GetDirectoryName(folder) is { } parent)
        {
            folder = parent;
        }

        // Unreal games: <Game>\<Game>\Binaries.
        return Path.GetDirectoryName(folder) is { } up && Path.GetFileName(up).Equals(Path.GetFileName(folder), StringComparison.OrdinalIgnoreCase)
            ? up
            : folder;
    }

    private static bool IsInside(string path, string folder) =>
        path.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

    /// <summary>The game's program: one Windows has seen run from this folder, else the best guess on disk.</summary>
    internal static string? FindExe(string folder, string name, List<string> seen)
    {
        if (seen.FirstOrDefault(e => IsInside(e, folder)) is { } known)
        {
            return known;
        }

        var files = Directory.EnumerateFiles(folder, "*.exe", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true })
            .Take(300)
            .Select(f => (f, new FileInfo(f).Length));
        return PickExe(name, files);
    }

    /// <summary>Skips helpers and installers; prefers a name like the game's, then the biggest file.</summary>
    internal static string? PickExe(string name, IEnumerable<(string Path, long Size)> files)
    {
        var game = Letters(name);
        return files
            .Where(f => !NotTheGame().IsMatch(Path.GetFileNameWithoutExtension(f.Path)))
            .OrderByDescending(f => Letters(Path.GetFileNameWithoutExtension(f.Path)) is { Length: > 2 } stem && (game.Contains(stem) || stem.Contains(game)))
            .ThenByDescending(f => f.Size)
            .Select(f => f.Path)
            .FirstOrDefault();
    }

    private static string Letters(string text) => new(text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
}
