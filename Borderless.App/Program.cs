using AwAUI;
using AwAUI.Desktop;
using AwAUI.Graphics;
using AwAUI.Imaging;
using AwAUI.Platform;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using Borderless.App.Helpers;
using Borderless.App.Localization;
using Borderless.App.Models;
using Borderless.App.Native;
using Borderless.App.Services;
using Borderless.App.Services.Migrations;
using Borderless.App.ViewModels;
using Borderless.App.Views;
using Size = AwAUI.Size;

namespace Borderless.App;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        using var singleInstance = Services.SingleInstanceGuard.ClaimPrimary(BorderlessApp.OnExistingInstanceRequested);
        if (singleInstance is null)
        {
            return 0;
        }

        return AwAppBuilder.Create()
            .UsePlatformDetect()
            .UseGpuRenderer(Array.IndexOf(args, "--software") < 0)
            .UseDefaultTextEngine()
            .ConfigureHost((host, ctx) =>
            {
                host.UseFluentTheme();
                AccentTheme.Attach(host);
                if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621))
                {
                    // AwAUI has no Mica before Windows 11 22H2, so the window stays white behind the dark theme's white text.
                    host.AddStyleSheet(AwAUI.Css.StyleSheet.Parse(
                        """:root:root[data-aw-fluent][data-theme="dark"] { --bl-window: #202020; }""", "no-mica"));
                }
                // Windows 11 style bars: thin, rounded, fade out when idle (AwAUI's classic bar is a fixed grey).
                host.Pipeline.ScrollbarStyle = ScrollbarStyle.Overlay;
                BorderlessApp.OnHostReady(ctx.Platform);
            })
            .Run<BorderlessApp>(args);
    }
}

public sealed class BorderlessApp : Application
{
    private static BorderlessApp? _current;
    private static bool _restoreWhenReady;

    private DesktopApplicationLifetime? _desktop;
    private Window? _mainWindow;
    private TrayIcon? _tray;
    private HotkeyService? _hotkeys;
    private RuleEngineService? _ruleEngine;
    private bool _quitting;

    public static MainViewModel MainViewModel { get; private set; } = null!;

    public static Window? MainWindow => _current?._mainWindow;

    public static IntPtr MainWindowHandle => MainWindow?.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;

    public override void OnFrameworkInitializationCompleted()
    {
        _current = this;
        if (Lifetime is not DesktopApplicationLifetime desktop)
        {
            return;
        }

        _desktop = desktop;
        // Close-to-tray hides the window; only Quit ends the process.
        desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;

        var settingsStore = new SettingsStore();
        var appSettings = settingsStore.Load();
        LanguageManager.Apply(appSettings.UiLanguage);

        var ruleStore = new RuleStore();
        var startupService = new StartupRegistrationService();
        var updateService = new UpdateService();

        try
        {
            new AppMigrationRunner().Run(new AppMigrationContext
            {
                Settings = appSettings,
                SettingsStore = settingsStore,
                Startup = startupService
            });
        }
        catch
        {
            // Migrations must not block app launch.
        }

        var settings = new AppSettingsViewModel(settingsStore, startupService, updateService);
        AccentTheme.Mode = settings.Theme;
        var loweredAudio = new LoweredAudioStore(settingsStore.Folder);
        var audio = new AudioMuteService(loweredAudio);
        loweredAudio.RestoreLeftovers(audio.RestoreLevel);
        if (loweredAudio.HasApps)
        {
            audio.RestoreApps();
        }

        var frontState = new FrontStateFile(settingsStore.Folder);
        var displayModes = new DisplayModeService(new Displays(), frontState) { Tested = settings.TestedModes };
        displayModes.RestoreLeftovers();
        var frontEffects = new FrontEffectsService(frontState);
        frontEffects.RestoreLeftovers();
        void ApplyFade() => audio.Fade = settings.FadeVolume ? AudioMuteService.FadeDurations(settings.FadeSpeed) : null;
        ApplyFade();
        settings.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(AppSettingsViewModel.FadeVolume) or nameof(AppSettingsViewModel.FadeSpeed))
            {
                ApplyFade();
            }
            else if (e.PropertyName is nameof(AppSettingsViewModel.LowerApps) or nameof(AppSettingsViewModel.LowerAppsLevel))
            {
                ApplyOtherApps();
            }
            else if (e.PropertyName is nameof(AppSettingsViewModel.Theme))
            {
                AccentTheme.Mode = settings.Theme;
            }
            else if (e.PropertyName is nameof(AppSettingsViewModel.TestedModes))
            {
                displayModes.Tested = settings.TestedModes;
            }
            else if (e.PropertyName is nameof(AppSettingsViewModel.Profiles))
            {
                RefreshTray();
            }
            else if (e.PropertyName is nameof(AppSettingsViewModel.HotkeysEnabled) or nameof(AppSettingsViewModel.RecordingHotkey))
            {
                ApplyHotkeys();
            }
        };
        _ruleEngine = new RuleEngineService(new WindowStyleService(), audio, new InputCaptureService(), frontEffects, displayModes);
        void ApplyOtherApps() => _ruleEngine!.OtherApps = (settings.LowerApps, settings.LowerAppsLevel);
        ApplyOtherApps();
        MainViewModel = new MainViewModel(ruleStore, _ruleEngine, new ProcessCatalogService(), settings);
        MainViewModel.RulesSaved += RefreshTray;
        MainViewModel.Settings.ProfilesChanged += RefreshTray;
        MainViewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ViewModels.MainViewModel.IsPaused))
            {
                RefreshTray();
            }
        };
        _ruleEngine.LastWindowChanged += RefreshTray;
        UiRefresh.Watch(MainViewModel);
        UiRefresh.Watch(Loc.Source);

        var unreadable = new[] { ruleStore.UnreadablePath, settingsStore.UnreadablePath }.OfType<string>().ToList();
        var startHidden = MainViewModel.Settings.StartInTray && !_restoreWhenReady;
        _mainWindow = new Window(new WindowOptions
        {
            Title = Loc.Get("AppTitle"),
            Size = new Size(1024, 680),
            MinWidth = 800,
            MinHeight = 520,
            Decorations = WindowDecorations.None,
            Backdrop = WindowBackdrop.Mica,
            StartupLocation = WindowStartupLocation.CenterScreen,
            ShowActivated = !startHidden,
            Icon = LoadIcon("Borderless.Iconx256.png"),
        })
        {
            Content = new Shell(),
        };
        _mainWindow.NonClientHitTest = ResizeEdgeAt;
        _mainWindow.ClosingRequested += OnMainWindowClosingRequested;
        _mainWindow.Deactivated += _ => MainViewModel.Settings.RecordingHotkey = null;
        _mainWindow.Opened += opened =>
        {
            // The frame exists now; AwAUI set its dark flag from Windows, not from the Theme setting.
            AccentTheme.ApplyVariant();
            // A WS_POPUP window without these is ignored by a taskbar click while active, so it never minimizes from there.
            var hwnd = MainWindowHandle;
            var style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GwlStyle);
            NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GwlStyle, style | NativeMethods.WsMinimizeBox | NativeMethods.WsSysMenu);
            Native.FramePacing.Active = true;
            if (startHidden)
            {
                _mainWindow.Hide();
            Native.FramePacing.Active = false;
                RefreshTray();
            }

            if (unreadable.Count > 0)
            {
                UiDispatch.Post(() => MessageDialog.Warning($"{Loc.Get("DataUnreadable")}\n\n{string.Join('\n', unreadable)}", AppMetadata.Product));
            }

            _ = MainViewModel.Settings.CheckForUpdatesOnStartupAsync();
        };
        Loc.Source.PropertyChanged += (_, _) =>
        {
            if (_mainWindow is { IsClosed: false })
            {
                _mainWindow.Title = Loc.Get("AppTitle");
            }

            RefreshTray();
        };
        desktop.MainWindow = _mainWindow;
    }

    public override void OnExit(int exitCode)
    {
        // First, so nothing below can keep the resolution, taskbar, power plan or volumes from being put back.
        _ruleEngine?.Dispose();
        _tray?.Dispose();
        _hotkeys?.Dispose();
        if (MainViewModel is not null)
        {
            MainViewModel.Settings.FlushSave();
            MainViewModel.FlushSave();
            try
            {
                MainViewModel.Settings.LaunchPendingUpdateInstaller();
            }
            catch
            {
                // Never block process exit on installer launch failure.
            }

            MainViewModel.Settings.Dispose();
        }

        base.OnExit(exitCode);
    }

    /// <summary>Called per window host; the first call attaches the UI dispatcher and creates the tray icon.</summary>
    internal static void OnHostReady(PlatformBackend platform)
    {
        UiDispatch.Attach(platform.Dispatcher);
        if (_current is { _hotkeys: null } starting && platform.GetService<GlobalHotKeyService>() is { } hotkeys)
        {
            starting._hotkeys = new HotkeyService(hotkeys, starting.OnHotkey);
            starting.ApplyHotkeys();
            if (platform.Screens is { } screens)
            {
                screens.Changed += UiRefresh.Request;
            }
        }

        if (_current is not { _tray: null } app || platform.GetService<TrayIconProvider>() is not { } trayProvider)
        {
            return;
        }

        app.CreateTray(trayProvider);
        if (_restoreWhenReady)
        {
            _restoreWhenReady = false;
            UiDispatch.Post(app.RestoreFromHidden);
        }
    }

    internal static void OnExistingInstanceRequested()
    {
        if (_current?._mainWindow is { IsShown: true })
        {
            _current.RestoreFromHidden();
            return;
        }

        _restoreWhenReady = true;
    }

    /// <summary>Title-bar X: hide when close-to-tray is on, otherwise quit.</summary>
    public static void CloseMainWindow()
    {
        if (MainViewModel.Settings.CloseToTray && _current?._mainWindow is { } window)
        {
            _current.HideToTray(window);
            return;
        }

        Shutdown();
    }

    public static void Shutdown()
    {
        if (_current is { _desktop: { } desktop } app)
        {
            app._quitting = true;
            desktop.Shutdown();
        }
    }

    private void CreateTray(TrayIconProvider provider)
    {
        _tray = provider.Create();
        _tray.Icon = LoadIcon("Borderless.Iconx24.png");
        _tray.ClickBehavior = TrayIconClickBehavior.ClickOpensActionRightClickOpensMenu;
        _tray.Clicked += ToggleWindowVisibility;
        _tray.IsVisible = true;
        RefreshTray();
    }

    private void ApplyHotkeys()
    {
        var settings = MainViewModel.Settings;
        settings.RefusedHotkeys = _hotkeys?.Apply(
            from action in Enum.GetValues<HotkeyAction>()
            let keys = settings.GetHotkey(action)
            where settings.HotkeysEnabled && settings.RecordingHotkey is null && keys is not null
            select (action, keys.Value)) ?? [];
    }

    private void OnHotkey(HotkeyAction action)
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        var window = RuleEngineService.ReadAppWindow(hwnd);
        if (action == HotkeyAction.NextProfile)
        {
            var profile = MainViewModel.Settings.NextProfile();
            NoteWindow.Show(hwnd, Loc.Format("NoteProfile", AppSettingsViewModel.ProfileName(profile)), MainViewModel.ProfileGamesText(profile));
        }
        else if (action != HotkeyAction.AddRule)
        {
            var (text, sub) = MainViewModel.ToggleFor(window, action);
            NoteWindow.Show(hwnd, text, sub ?? window?.Title ?? NativeMethods.ReadTitle(hwnd));
        }
        else if (window is { } w && !RuleEngineService.IsShellWindow(NativeMethods.ReadClassName(hwnd), w.ExecutableName))
        {
            AddRuleFor(w);
        }
        else
        {
            NoteWindow.Show(hwnd, Loc.Get("NoteNoWindow"), null);
        }
    }

    private void AddRuleFor(AppWindow window)
    {
        MainViewModel.OpenRuleFor(window);
        RestoreFromHidden();
    }

    private void OnMainWindowClosingRequested(WindowClosingEventArgs e)
    {
        // Close-to-tray: X only hides. Quit comes from the tray menu.
        if (_quitting || e.IsProgrammatic || !MainViewModel.Settings.CloseToTray)
        {
            return;
        }

        e.Cancel = true;
        HideToTray(_mainWindow!);
    }

    private void HideToTray(Window window)
    {
        // Nobody can answer "Keep this resolution?" in a hidden window.
        MainViewModel.EndTest(keep: false);
        window.Hide();
        Native.FramePacing.Active = false;
        RefreshTray();
    }

    private void ToggleWindowVisibility()
    {
        if (_mainWindow is { IsVisible: true })
        {
            HideToTray(_mainWindow);
            return;
        }

        RestoreFromHidden();
    }

    private void RestoreFromHidden()
    {
        if (_mainWindow is null || _mainWindow.IsClosed)
        {
            return;
        }

        _mainWindow.Show();
        Native.FramePacing.Active = true;
        _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
        if (MainWindowHandle != IntPtr.Zero)
        {
            NativeMethods.SetForegroundWindow(MainWindowHandle);
        }

        RefreshTray();
        UiRefresh.Request();
    }

    // The tray reads the menu each time it opens, so a new model is enough.
    private void RefreshTray()
    {
        if (_tray is null || _ruleEngine is null)
        {
            return;
        }

        var rules = new NativeMenu();
        foreach (var rule in MainViewModel.Rules)
        {
            var id = rule.Id;
            // & marks an access key in Windows menus.
            rules.Items.Add(new NativeMenuItem(rule.DisplayName.Replace("&", "&&"), () => MainViewModel.ToggleRule(id)) { IsChecked = rule.IsEnabled });
        }

        var settings = MainViewModel.Settings;
        var profiles = new NativeMenu();
        foreach (var profile in settings.Profiles)
        {
            var id = profile.Id;
            profiles.Items.Add(new NativeMenuItem(AppSettingsViewModel.ProfileName(profile).Replace("&", "&&"), () => settings.ActiveProfileId = id) { IsChecked = profile == settings.ActiveProfile });
        }

        var menu = new NativeMenu();
        menu.Items.Add(new NativeMenuItem(Loc.Get("NavRules")) { Submenu = rules, IsEnabled = rules.Items.Count > 0 });
        menu.Items.Add(new NativeMenuItem(Loc.Format("TrayProfile", AppSettingsViewModel.ProfileName(settings.ActiveProfile).Replace("&", "&&"))) { Submenu = profiles });
        menu.Items.Add(new NativeMenuItem(Loc.Get("TrayAddRule"), AddRuleFromLastWindow) { IsEnabled = _ruleEngine.LastWindow != 0 });
        menu.Items.Add(new NativeMenuItem(Loc.Get(MainViewModel.IsPaused ? "TrayResume" : "TrayPause"), () => MainViewModel.IsPaused = !MainViewModel.IsPaused));
        menu.Items.Add(NativeMenuItem.Separator());
        menu.Items.Add(new NativeMenuItem(Loc.Get(_mainWindow is { IsVisible: true } ? "TrayHide" : "TrayShow"), ToggleWindowVisibility));
        menu.Items.Add(new NativeMenuItem(Loc.Get("TrayQuit"), Shutdown));
        _tray.Menu = menu;
        _tray.ToolTip = Loc.Get("AppTitle");
    }

    private void AddRuleFromLastWindow()
    {
        if (RuleEngineService.ReadAppWindow(_ruleEngine!.LastWindow) is { } window)
        {
            AddRuleFor(window);
        }
    }

    // Decorations.None has no native frame, so the outer edge acts as the resize border (AwAUI ignores it while maximized).
    private WindowHitTestKind ResizeEdgeAt(Point p)
    {
        const double Edge = 6, Corner = 12;
        var size = _mainWindow!.ClientSize;
        bool left = p.X < Edge, right = p.X >= size.Width - Edge, top = p.Y < Edge, bottom = p.Y >= size.Height - Edge;
        bool nearLeft = p.X < Corner, nearRight = p.X >= size.Width - Corner, nearTop = p.Y < Corner, nearBottom = p.Y >= size.Height - Corner;
        if ((top && nearLeft) || (left && nearTop)) return WindowHitTestKind.ResizeNorthWest;
        if ((top && nearRight) || (right && nearTop)) return WindowHitTestKind.ResizeNorthEast;
        if ((bottom && nearLeft) || (left && nearBottom)) return WindowHitTestKind.ResizeSouthWest;
        if ((bottom && nearRight) || (right && nearBottom)) return WindowHitTestKind.ResizeSouthEast;
        if (left) return WindowHitTestKind.ResizeWest;
        if (right) return WindowHitTestKind.ResizeEast;
        if (top) return WindowHitTestKind.ResizeNorth;
        return bottom ? WindowHitTestKind.ResizeSouth : WindowHitTestKind.Default;
    }

    internal static Bitmap? LoadIcon(string resource)
    {
        using var stream = typeof(BorderlessApp).Assembly.GetManifestResourceStream(resource);
        if (stream is null)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return PngCodec.Decode(buffer.ToArray());
    }
}
