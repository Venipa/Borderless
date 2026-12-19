using System.IO;
using Borderless.App.Helpers;
using Borderless.App.Models;

namespace Borderless.App.Services;

public sealed class SettingsStore
{
    private readonly DataFile<AppSettings> _file;

    /// <summary>Data folder shared by the other per-user files (lowered-audio.json).</summary>
    public string Folder { get; }

    public SettingsStore(string? folder = null)
    {
        Folder = folder ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Borderless");
        Directory.CreateDirectory(Folder);
        _file = new(Path.Combine(Folder, "settings.json"), AppJson.Default.AppSettings);
    }

    public string? UnreadablePath => _file.UnreadablePath;

    public AppSettings Load()
    {
        var settings = _file.Load() ?? new AppSettings();
        settings.Defaults ??= new RuleDefaults();
        return settings;
    }

    public void Save(AppSettings settings) => _file.Save(settings);
}
