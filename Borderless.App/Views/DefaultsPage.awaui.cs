using AwAUI.Controls;
using AwAUI.UI;
using Borderless.App.Localization;
using Borderless.App.Models;
using Borderless.App.ViewModels;

namespace Borderless.App.Views;

public partial class DefaultsPage
{
    private readonly SmoothWheel _wheel = new();

    private IDisposable? _refresh;

    private static MainViewModel Vm => BorderlessApp.MainViewModel;

    private static AppSettingsViewModel S => Vm.Settings;

    protected override void OnMount() => _refresh = UiRefresh.Subscribe(Invalidate);

    protected override void OnUnmount() => _refresh?.Dispose();

    private readonly Ref<Element> _renameBox = new();
    private bool _renaming;
    private string _renameText = string.Empty;

    private static RuleDefaults Edited => S.Profiles[S.EditedProfile];

    private void Select(int index)
    {
        _renaming = false;
        S.SelectProfile(index);
        Invalidate();
    }

    private static string Meta()
    {
        var games = Vm.ProfileGamesText(Edited);
        return Edited == S.ActiveProfile ? Loc.Format("ProfileMetaActive", games) : games;
    }

    private (string Text, Action Run, bool Danger)[] Actions(int index)
    {
        var profile = S.Profiles[index];
        var list = new List<(string, Action, bool)>
        {
            (Loc.Get("ProfileRename"), () => StartRename(index), false),
            (Loc.Get("ProfileDuplicate"), () => S.AddProfile(profile), false),
        };
        if (profile != S.ActiveProfile)
        {
            list.Add((Loc.Get("ProfileMakeActive"), () => S.ActiveProfileId = profile.Id, false));
        }

        if (index > 0)
        {
            list.Add((Loc.Get("ProfileDelete"), () => AskDelete(index), true));
        }

        return [.. list];
    }

    private NodeList TabMenu(int index) =>
        [.. Actions(index).Select(a => (Node)new MenuItem { Header = a.Text, OnClick = _ => a.Run() })];

    private NodeList MoreMenu() =>
        [.. Actions(S.EditedProfile).Select(a => (Node)new MenuFlyoutItem { Children = [new Text(a.Text)], OnClick = _ => a.Run() })];

    private void StartRename(int index)
    {
        Select(index);
        _renameText = AppSettingsViewModel.ProfileName(S.Profiles[index]);
        _renaming = true;
        Invalidate();
        UiDispatch.Post(() => _renameBox.Current?.Focus());
    }

    private void FinishRename()
    {
        S.RenameProfile(S.EditedProfile, _renameText);
        _renaming = false;
        Invalidate();
    }

    private void OnRenameKey(KeyEvent e)
    {
        if (e.Key == "Enter")
        {
            FinishRename();
        }
        else if (e.Key == "Escape")
        {
            _renaming = false;
            e.StopPropagation();
            Invalidate();
        }
    }

    private static void AskDelete(int index)
    {
        var profile = S.Profiles[index];
        Vm.Prompt = new PendingConfirm(
            Loc.Format("ProfileDeleteTitle", AppSettingsViewModel.ProfileName(profile)),
            Loc.Format("ProfileDeleteText", AppSettingsViewModel.ProfileName(S.Profiles[0])),
            Loc.Get("ProfileDelete"),
            Loc.Get("Cancel"),
            () => S.DeleteProfile(S.Profiles.ToList().IndexOf(profile)));
    }

    private static int MatchIndex
    {
        get
        {
            for (var i = 0; i < S.MatchConditionOptions.Count; i++)
            {
                if (S.MatchConditionOptions[i].Value == S.DefaultMatchCondition)
                {
                    return i;
                }
            }

            return 0;
        }
    }

    private static void SetAudio(bool on, int level)
    {
        S.DefaultMuteInBackground = on;
        S.DefaultBackgroundVolume = level;
    }

    private static void OnMatchChanged(int index)
    {
        if (index >= 0 && index < S.MatchConditionOptions.Count)
        {
            S.DefaultMatchCondition = S.MatchConditionOptions[index].Value;
        }
    }

    private static string? MatchText(object? item) => (item as MatchConditionOption)?.DisplayName;
}
