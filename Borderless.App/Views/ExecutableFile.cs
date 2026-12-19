using System.IO;
using AwAUI.Platform;
using Borderless.App.Localization;

namespace Borderless.App.Views;

/// <summary>The "Choose executable…" file window of the app lists.</summary>
internal static class ExecutableFile
{
    /// <summary>The search field gets the focus back when the window closes; its list must not open again then.</summary>
    public static bool IsChoosing { get; private set; }

    /// <summary>Calls <paramref name="chosen"/> on the UI thread with the file name, without the folder.</summary>
    public static async Task ChooseAsync(Action<string> chosen)
    {
        if (IsChoosing || BorderlessApp.MainWindow?.StorageProvider is not { } storage)
        {
            return;
        }

        IsChoosing = true;
        try
        {
            var file = await storage.OpenFileAsync(new FilePickerOptions
            {
                Title = Loc.Get("ChooseExecutable").TrimEnd('…'),
                FileTypes = { new FilePickerFileType("EXE") { Patterns = { "*.exe" } } }
            });
            if (file is not null)
            {
                UiDispatch.Post(() => chosen(Path.GetFileName(file.Path)));
            }
        }
        finally
        {
            UiDispatch.Post(() => IsChoosing = false);
        }
    }
}
