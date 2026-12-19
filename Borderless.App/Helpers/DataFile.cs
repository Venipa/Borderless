using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Borderless.App.Helpers;

/// <summary>A JSON file in the data folder. One that cannot be read is copied to .bak before it is written again.</summary>
internal sealed class DataFile<T>(string path, JsonTypeInfo<T> type) where T : class
{
    private const int ReadAttempts = 5;
    private const int RetryMs = 100;

    /// <summary>The path when the last <see cref="Load"/> failed, until a copy is kept.</summary>
    public string? UnreadablePath { get; private set; }

    /// <summary>Null when the file does not exist or cannot be read.</summary>
    public T? Load()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var value = File.Exists(path) ? JsonSerializer.Deserialize(File.ReadAllText(path), type) ?? throw new JsonException() : null;
                UnreadablePath = null;
                return value;
            }
            catch (IOException) when (attempt < ReadAttempts)
            {
                // Backup and antivirus programs lock files for a moment.
                Thread.Sleep(RetryMs);
            }
            catch
            {
                UnreadablePath = path;
                return null;
            }
        }
    }

    public void Save(T value)
    {
        if (UnreadablePath is not null && File.Exists(path))
        {
            File.Copy(path, path + ".bak", overwrite: true);
        }

        UnreadablePath = null;
        AtomicFile.WriteAllText(path, JsonSerializer.Serialize(value, type));
    }
}
