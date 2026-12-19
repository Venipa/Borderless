using System.IO;
using AwAUI.Controls;
using AwAUI.Platform;
using AwAUI.UI;
using Borderless.App.Localization;
using Borderless.App.Models;
using Borderless.App.Native;
using Borderless.App.Services;
using Borderless.App.ViewModels;

namespace Borderless.App.Views;

public partial class SettingsPage
{
    private readonly SmoothWheel _wheel = new();

    private IDisposable? _refresh;

    private static MainViewModel Vm => BorderlessApp.MainViewModel;

    private static AppSettingsViewModel S => Vm.Settings;

    protected override void OnMount() => _refresh = UiRefresh.Subscribe(Invalidate);

    protected override void OnUnmount() => _refresh?.Dispose();

    // By SettingsTab.
    private static readonly string[] TabTexts = ["SettingsGeneralGroup", "HotkeysGroup", "SettingsAudioGroup", "NavRules", "SettingsUpdatesGroup"];

    private static string TabId(int index) => "settings-tab-" + index;

    private static List<TabStripItem> Tabs() =>
        [.. TabTexts.Select((text, i) => new TabStripItem(Loc.Get(text)) { Id = TabId(i), ControlsId = "settings-panel" })];

    private void SelectTab(int index)
    {
        S.SettingsTab = (SettingsTab)index;
        _wheel.Controller.JumpTo(0, 0);
    }

    private static int LanguageIndex
    {
        get
        {
            for (var i = 0; i < S.LanguageOptions.Count; i++)
            {
                if (ReferenceEquals(S.LanguageOptions[i], S.SelectedLanguage))
                {
                    return i;
                }
            }

            return 0;
        }
    }

    private static void OnLanguageChanged(int index)
    {
        if (index >= 0 && index < S.LanguageOptions.Count)
        {
            S.SelectedLanguage = S.LanguageOptions[index];
        }
    }

    private static string? LanguageText(object? item) => (item as LanguageOption)?.DisplayName;

    private static readonly FadeSpeed[] FadeSpeeds = [FadeSpeed.Short, FadeSpeed.Medium, FadeSpeed.Long];

    private static void OnFadeSpeedChanged(int index)
    {
        if (index >= 0 && index < FadeSpeeds.Length)
        {
            S.FadeSpeed = FadeSpeeds[index];
        }
    }

    // Null until the list was read for the menu that is open.
    private IReadOnlyList<string>? _audioApps;

    private void OnAddAppOpen(bool open)
    {
        _audioApps = null;
        if (open)
        {
            _ = LoadAudioAppsAsync();
        }
    }

    private async Task LoadAudioAppsAsync()
    {
        var apps = await Vm.ReadAppsToLowerAsync().ConfigureAwait(false);
        UiDispatch.Post(() =>
        {
            _audioApps = apps;
            Invalidate();
        });
    }

    private NodeList AppItems()
    {
        if (_audioApps is not { Count: > 0 } apps)
        {
            return [new MenuFlyoutItem { IsEnabled = false, Children = [new Text(_audioApps is null ? "…" : Loc.Get("AddAppNone"))] }];
        }

        return [.. apps.Select(app => new MenuFlyoutItem { OnClick = _ => S.LowerApps = [.. S.LowerApps, app], Children = [new Text(app)] })];
    }

    private static FilePickerOptions JsonPicker(string title) => new()
    {
        Title = title,
        DefaultExtension = "json",
        FileTypes = { new FilePickerFileType("JSON") { Patterns = { "*.json" } } }
    };

    private static async Task ExportAsync()
    {
        var options = JsonPicker(Loc.Get("ExportButton").TrimEnd('…'));
        options.SuggestedFileName = "borderless-rules.json";
        if (BorderlessApp.MainWindow?.StorageProvider is { } storage && await storage.SaveFileAsync(options) is { } file)
        {
            UiDispatch.Post(() => ExportTo(file.Path));
        }
    }

    private static void ExportTo(string path)
    {
        try
        {
            RuleStore.Write(path, Vm.Rules);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageDialog.Error(Loc.Format("ExportFailed", ex.Message), AppMetadata.Product);
        }
    }

    private static async Task ImportAsync()
    {
        if (BorderlessApp.MainWindow?.StorageProvider is { } storage
            && await storage.OpenFileAsync(JsonPicker(Loc.Get("ImportButton").TrimEnd('…'))) is { } file)
        {
            UiDispatch.Post(() => ImportFrom(file.Path));
        }
    }

    private static void ImportFrom(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            // One byte more than allowed is enough to know, whatever size the file reports.
            var buffer = new byte[RuleImport.MaxBytes + 1];
            var length = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
            using var reader = new StreamReader(new MemoryStream(buffer, 0, length));
            Vm.RequestImport(length > RuleImport.MaxBytes ? string.Empty : reader.ReadToEnd());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageDialog.Error(Loc.Format("ImportFailed", ex.Message), AppMetadata.Product);
        }
    }

    private static string? FadeSpeedText(object? item) => item is FadeSpeed speed ? Loc.Get("FadeSpeed" + speed) : null;
}
