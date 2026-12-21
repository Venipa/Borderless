using AwAUI.Controls;
using AwAUI.UI;
using Borderless.App.Localization;
using Borderless.App.Native;
using Borderless.App.Services;
using Borderless.App.ViewModels;

namespace Borderless.App.Views;

public partial class GamesPage
{
    private static readonly Node SearchIcon = new Svg(Icons.Search) { Class = "ico search-icon" };

    private readonly SmoothWheel _wheel = new();
    // Kept across visits, so coming back from a rule page shows the same list at the same place.
    private static string _savedSearch = string.Empty;
    private static GameStore? _savedStore;
    private static int _savedSort;
    private static double _savedOffset;

    private readonly State<string> _search = new(_savedSearch);
    private readonly State<GameStore?> _store = new((GameStore?)_savedStore);
    // 0 = last played, 1 = name.
    private readonly State<int> _sort = new(_savedSort);
    private IDisposable? _refresh;

    private static MainViewModel Vm => BorderlessApp.MainViewModel;

    private static AppSettingsViewModel S => Vm.Settings;

    protected override void OnMount()
    {
        _refresh = UiRefresh.Subscribe(Invalidate);
        Vm.LoadGames();
        if (_savedOffset > 0)
        {
            _ = RestoreScrollAsync(_savedOffset);
        }
    }

    protected override void OnUnmount()
    {
        _refresh?.Dispose();
        (_savedSearch, _savedStore, _savedSort, _savedOffset) = (_search.Value, _store.Value, _sort.Value, _wheel.Controller.OffsetY);
    }

    // The list has no height until its first layout, so wait for it (a few frames at most).
    private async Task RestoreScrollAsync(double offset)
    {
        var c = _wheel.Controller;
        for (var i = 0; i < 30 && c.MaxOffset.Y < Math.Min(offset, 1); i++)
        {
            await Task.Delay(16);
        }

        UiDispatch.Post(() => c.JumpTo(0, offset));
    }

    private static string ChipKey(GameStore? store) => store?.ToString() ?? "all";

    private static List<string> SortChoices() => [Loc.Get("GamesSortRecent"), Loc.Get("GamesSortName")];

    // "All" first, then the stores that have games, biggest first.
    private static IEnumerable<(GameStore? Store, int Count)> Stores(IReadOnlyList<InstalledGame> games) =>
        games.GroupBy(g => g.Store)
            .OrderByDescending(g => g.Count())
            .Select(g => ((GameStore?)g.Key, g.Count()))
            .Prepend((null, games.Count));

    private static string StoreName(GameStore? store) => store switch
    {
        null => Loc.Get("GamesAll"),
        GameStore.Other => Loc.Get("GamesOther"),
        _ => store.ToString()!,
    };

    private List<InstalledGame> Visible()
    {
        var query = _search.Value.Trim();
        var games = (Vm.Games ?? [])
            .Where(g => _store.Value is null || g.Store == _store.Value)
            .Where(g => query.Length == 0 || g.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase));
        return (_sort.Value == 0
                ? games.OrderByDescending(g => g.LastPlayed ?? DateTime.MinValue).ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)
                : games.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase))
            .ToList();
    }

    private void SetList(bool list)
    {
        if (S.GamesAsList == list)
        {
            Invalidate();
            return;
        }

        S.GamesAsList = list;
        _wheel.Controller.JumpTo(0, 0);
        Invalidate();
    }

    private static Node RuleTag(InstalledGame game) => Vm.RuleFor(game) is { } rule
        ? new Span { Class = "game-tag", Children = [new Text(RulesPage.ProfileTagText(rule) ?? Loc.Get("ProfileOwnSettings"))] }
        : new Text(Loc.Get("GamesNoRule")) { Class = "game-norule" };

    // "Steam · 2 days ago".
    private static string Sub(InstalledGame game) =>
        game.LastPlayed is { } last ? $"{StoreName(game.Store)} · {Played(last, DateTime.Now)}" : StoreName(game.Store);

    internal static string Played(DateTime last, DateTime now) => (now.Date - last.Date).Days switch
    {
        <= 0 => Loc.Get("GamesPlayedToday"),
        1 => Loc.Get("GamesPlayedYesterday"),
        < 7 and var days => Loc.Format("GamesPlayedDays", days),
        _ => last.ToString("d", System.Globalization.CultureInfo.CurrentUICulture),
    };

    private void ClearFilters()
    {
        _search.Value = string.Empty;
        _store.Value = null;
    }

    // "Stardew Valley" -> "SV"; one word -> its first two letters.
    internal static string Initials(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => char.IsLetterOrDigit(w[0])).ToList();
        return words.Count switch
        {
            0 => "?",
            1 => words[0][..Math.Min(2, words[0].Length)].ToUpperInvariant(),
            _ => string.Concat(words.Take(2).Select(w => char.ToUpperInvariant(w[0]))),
        };
    }
}
