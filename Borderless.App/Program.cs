using AwAUI;
using AwAUI.Desktop;
using AwAUI.Graphics;
using AwAUI.Imaging;
using AwAUI.Platform;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using Borderless.App.Helpers;
using Borderless.App.Localization;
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
                FluentTheme.SetVariant(host.Root, FluentThemeVariant.Dark);
                AccentTheme.Attach(host);
                // Windows 11 style bars: thin, rounded, fade out when idle (AwAUI's classic bar is a light-theme grey).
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
    private NativeMenuItem? _trayToggleItem;
    private RuleEngineService? _ruleEngine;
    private bool _quitting;

    public static MainViewModel MainViewModel { get; private set; } = null!;

    public static ProcessCatalogService ProcessCatalog { get; private set; } = null!;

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

        ProcessCatalog = new ProcessCatalogService();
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
        var loweredAudio = new LoweredAudioStore(settingsStore.Folder);
        var audio = new AudioMuteService(loweredAudio);
        loweredAudio.RestoreLeftovers(audio.RestoreLevel);
        void ApplyFade() => audio.Fade = settings.FadeVolume ? AudioMuteService.FadeDurations(settings.FadeSpeed) : null;
        ApplyFade();
        settings.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(AppSettingsViewModel.FadeVolume) or nameof(AppSettingsViewModel.FadeSpeed))
            {
                ApplyFade();
            }
        };
        _ruleEngine = new RuleEngineService(new WindowStyleService(), audio, new InputCaptureService());
        MainViewModel = new MainViewModel(ruleStore, _ruleEngine, ProcessCatalog, settings);
        UiRefresh.Watch(MainViewModel);
        UiRefresh.Watch(Loc.Source);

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
        _mainWindow.Opened += opened =>
        {
            Native.FramePacing.Active = true;
            if (startHidden)
            {
                _mainWindow.Hide();
            Native.FramePacing.Active = false;
                RefreshTrayToggle();
            }

            _ = MainViewModel.Settings.CheckForUpdatesOnStartupAsync();
        };
        Loc.Source.PropertyChanged += (_, _) =>
        {
            if (_mainWindow is { IsClosed: false })
            {
                _mainWindow.Title = Loc.Get("AppTitle");
            }

            RefreshTrayToggle();
        };
        desktop.MainWindow = _mainWindow;
    }

    public override void OnExit(int exitCode)
    {
        _tray?.Dispose();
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

        _ruleEngine?.Dispose();
        base.OnExit(exitCode);
    }

    /// <summary>Called per window host; the first call attaches the UI dispatcher and creates the tray icon.</summary>
    internal static void OnHostReady(PlatformBackend platform)
    {
        UiDispatch.Attach(platform.Dispatcher);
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
            window.Hide();
            Native.FramePacing.Active = false;
            _current.RefreshTrayToggle();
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
        _trayToggleItem = new NativeMenuItem(string.Empty, ToggleWindowVisibility);
        var menu = new NativeMenu();
        menu.Items.Add(_trayToggleItem);
        menu.Items.Add(NativeMenuItem.Separator());
        menu.Items.Add(new NativeMenuItem(Loc.Get("TrayQuit"), Shutdown));

        _tray = provider.Create();
        _tray.Icon = LoadIcon("Borderless.Iconx24.png");
        _tray.ToolTip = Loc.Get("AppTitle");
        _tray.ClickBehavior = TrayIconClickBehavior.ClickOpensActionRightClickOpensMenu;
        _tray.Menu = menu;
        _tray.Clicked += ToggleWindowVisibility;
        _tray.IsVisible = true;
        RefreshTrayToggle();
    }

    private void OnMainWindowClosingRequested(WindowClosingEventArgs e)
    {
        // Close-to-tray: X only hides. Quit comes from the tray menu.
        if (_quitting || e.IsProgrammatic || !MainViewModel.Settings.CloseToTray)
        {
            return;
        }

        e.Cancel = true;
        _mainWindow?.Hide();
        Native.FramePacing.Active = false;
        RefreshTrayToggle();
    }

    private void ToggleWindowVisibility()
    {
        if (_mainWindow is { IsVisible: true })
        {
            _mainWindow.Hide();
            Native.FramePacing.Active = false;
            RefreshTrayToggle();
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

        RefreshTrayToggle();
        UiRefresh.Request();
    }

    private void RefreshTrayToggle()
    {
        if (_trayToggleItem is null || _tray is null)
        {
            return;
        }

        _trayToggleItem.Text = _mainWindow is { IsVisible: true } ? Loc.Get("TrayHide") : Loc.Get("TrayShow");
        if (_tray.Menu is { } menu)
        {
            menu.Items[^1].Text = Loc.Get("TrayQuit");
            menu.NotifyChanged();
        }

        _tray.ToolTip = Loc.Get("AppTitle");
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
