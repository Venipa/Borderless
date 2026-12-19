using System.IO;
using System.Text;

namespace Borderless.App.Helpers;

/// <summary>Write-then-rename, so a crash or kill mid-save leaves the old file intact instead of an empty one.</summary>
internal static class AtomicFile
{
    private static readonly object Gate = new();

    public static void WriteAllText(string path, string contents)
    {
        var temp = path + ".tmp";
        lock (Gate)
        {
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
            {
                writer.Write(contents);
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }

            try
            {
                File.Move(temp, path, overwrite: true);
            }
            catch
            {
                File.Delete(temp);
                throw;
            }
        }
    }
}
