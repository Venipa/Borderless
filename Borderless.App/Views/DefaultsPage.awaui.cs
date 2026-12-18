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
