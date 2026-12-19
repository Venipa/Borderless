using System.IO;
using AwAUI.Platform;
using AwAUI.Svg;
using AwAUI.UI;
using Borderless.App.Localization;
using Borderless.App.Models;
using Borderless.App.Native;
using Borderless.App.ViewModels;

namespace Borderless.App.Views;

/// <summary>Settings, Audio: search field that adds apps to the "Apps to lower" list, and the chosen apps.</summary>
public partial class AppsToLower
{
    private static readonly Node SearchIcon = new Svg(Icons.Search) { Class = "ico search-icon" };

    private readonly Ref<Element> _host = new();
    private readonly PickerKeys _keys = new();
    private IDisposable? _refresh;

    // Read once per opening; the previous list stays until the new one is there.
    private IReadOnlyList<AppChoice>? _apps;
    private string _query = string.Empty;
    private bool _open;
    private bool _choosing;

    private static AppSettingsViewModel S => BorderlessApp.MainViewModel.Settings;

    protected override void OnMount() => _refresh = UiRefresh.Subscribe(Invalidate);

    protected override void OnUnmount() => _refresh?.Dispose();

    private List<PickerRow> Rows()
    {
        var rows = new List<PickerRow>();
        var apps = AppChoice.Filter(_apps ?? [], S.LowerApps, _query);
        foreach (var group in apps.GroupBy(a => a.HasSound))
        {
            rows.Add(new PickerRow(PickerRowKind.Header, Loc.Get(group.Key ? "AppsWithSound" : "OtherApps")));
            rows.AddRange(group.Select(a => new PickerRow(PickerRowKind.App, a.Name, a.Title, a.Path)));
        }

        if (AppChoice.Offer(apps, S.LowerApps, _query) is { } name)
        {
            rows.Add(new PickerRow(PickerRowKind.Add, Loc.Format("AddNamedApp", name)));
        }

        return rows;
    }

    private string EmptyText() =>
        AppChoice.TypedName(_query) is { } name && S.LowerApps.Contains(name, StringComparer.OrdinalIgnoreCase)
            ? Loc.Format("AppAlreadyAdded", name)
            : _apps is null ? "…" : Loc.Get("AddAppNone");

    private void Open()
    {
        // The field gets the focus back when the file window closes.
        if (_open || _choosing)
        {
            return;
        }

        _open = true;
        Invalidate();
        _ = LoadAsync();
    }

    private void Close()
    {
        _open = false;
        Invalidate();
    }

    private async Task LoadAsync()
    {
        var apps = await BorderlessApp.MainViewModel.ReadAppsToLowerAsync().ConfigureAwait(false);
        UiDispatch.Post(() =>
        {
            _apps = apps;
            Invalidate();
        });
        AppIcons.Load(apps.Select(a => a.Path));
    }

    private void OnQueryChanged(string text)
    {
        _query = text;
        Open();
        Invalidate();
    }

    private void OnFocusOut(FocusEvent e)
    {
        if (e.RelatedTarget is { } target && _host.Current?.IsInclusiveAncestorOf(target) == true)
        {
            return;
        }

        Close();
    }

    private void OnKey(KeyEvent e)
    {
        if (!_open)
        {
            if (e.Key is "ArrowDown" or "ArrowUp")
            {
                e.PreventDefault();
                Open();
            }

            return;
        }

        if (e.Key == "Escape")
        {
            e.PreventDefault();
            Close();
            return;
        }

        _keys.Handler?.Invoke(e);
    }

    private void Add(PickerRow row) => Add(row.Kind == PickerRowKind.Add ? AppChoice.TypedName(_query) ?? string.Empty : row.Text);

    private void Add(string name)
    {
        S.LowerApps = AppChoice.Add(S.LowerApps, name);
        _query = string.Empty;
        Invalidate();
    }

    private async Task ChooseAsync()
    {
        if (_choosing || BorderlessApp.MainWindow?.StorageProvider is not { } storage)
        {
            return;
        }

        _choosing = true;
        Close();
        try
        {
            var file = await storage.OpenFileAsync(new FilePickerOptions
            {
                Title = Loc.Get("ChooseExecutable").TrimEnd('…'),
                FileTypes = { new FilePickerFileType("EXE") { Patterns = { "*.exe" } } }
            });
            if (file is not null)
            {
                UiDispatch.Post(() => Add(Path.GetFileName(file.Path)));
            }
        }
        finally
        {
            UiDispatch.Post(() => _choosing = false);
        }
    }
}
