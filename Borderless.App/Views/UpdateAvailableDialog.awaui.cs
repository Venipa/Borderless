using AwAUI;
using AwAUI.Platform;
using AwAUI.UI;
using Borderless.App.Localization;
using Borderless.App.Models;
using Borderless.App.Services;

namespace Borderless.App.Views;

public partial class UpdateAvailableDialog
{
    private readonly SmoothWheel _wheel = new();

    public UpdateCheckResult Update { get; set; } = null!;

    private Window? CurrentWindow => Root?.Host?.TopLevel;

    private string VersionLine => string.Format(Loc.Get("UpdateWindowVersionFormat"), Update.RemoteVersion, Update.LocalVersion);

    private string? ReleaseTitle => string.IsNullOrWhiteSpace(Update.ReleaseName) ? Update.TagName : Update.ReleaseName;

    private string Notes => Update.ReleaseBody?.Trim() is { Length: > 0 } notes ? notes : Loc.Get("UpdateWindowNoNotes");

    private void Done(UpdatePromptResult result) => CurrentWindow?.Close(result);

    private void OnKey(KeyEvent e)
    {
        if (e.Key == "Escape")
        {
            Done(UpdatePromptResult.Cancel);
        }
    }

    private void OnDragStart(PointerEvent e)
    {
        if (e.Button == PointerButtons.Left)
        {
            CurrentWindow?.BeginDragMove();
        }
    }

    /// <summary>Shows the dialog modal over the main window; closing it any other way means Cancel.</summary>
    public static async Task<UpdatePromptResult> ShowAsync(UpdateCheckResult update)
    {
        ArgumentNullException.ThrowIfNull(update);
        var window = new Window(new WindowOptions
        {
            Title = Loc.Get("UpdateWindowTitle"),
            Size = new Size(560, 520),
            MinWidth = 420,
            MinHeight = 360,
            Decorations = WindowDecorations.None,
            Backdrop = WindowBackdrop.Mica,
            Icon = BorderlessApp.LoadIcon("Borderless.Iconx256.png"),
            StartupLocation = WindowStartupLocation.CenterOwner,
        })
        {
            Content = new UpdateAvailableDialog { Update = update },
        };

        if (BorderlessApp.MainWindow is { IsShown: true, IsClosed: false } owner)
        {
            return await window.ShowDialogAsync<UpdatePromptResult?>(owner).ConfigureAwait(false) ?? UpdatePromptResult.Cancel;
        }

        // Main window hidden in tray: show standalone and wait for close.
        var tcs = new TaskCompletionSource<UpdatePromptResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        window.Closed += w => tcs.TrySetResult(w.DialogResult as UpdatePromptResult? ?? UpdatePromptResult.Cancel);
        window.Show();
        return await tcs.Task.ConfigureAwait(false);
    }
}
