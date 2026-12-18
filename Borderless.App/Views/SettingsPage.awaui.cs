using AwAUI.UI;
using Borderless.App.Localization;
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
}
