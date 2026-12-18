using System.IO;
using System.Text.Json;
using Borderless.App.Helpers;
using Borderless.App.Models;

namespace Borderless.App.Services;

public sealed class SettingsStore
{
    private readonly string _filePath;

    /// <summary>Data folder shared by the other per-user files (lowered-audio.json).</summary>
    public string Folder { get; }

    public SettingsStore()
    {
        Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Borderless");
        Directory.CreateDirectory(Folder);
        _filePath = Path.Combine(Folder, "settings.json");
    }

    public AppSettings Load()
    {
        if (!File.Exists(_filePath))
        {
            return new AppSettings();
        }

        try
        {
            var json = File.ReadAllText(_filePath);
            return JsonSerializer.Deserialize(json, AppJson.Default.AppSettings) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        var json = JsonSerializer.Serialize(settings, AppJson.Default.AppSettings);
        AtomicFile.WriteAllText(_filePath, json);
    }
}
