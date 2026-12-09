using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Styling;
using Avalonia.Threading;
using Polhem.Chat.Avalonia;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Views;
using PolhemMd.Theme;

namespace PolhemMd;

public sealed class PolhemMdApp : Application
{
    private AppSession? _appSession;

    /// <summary>The app's claim to be the user's only running app, which later starts hand their files to.</summary>
    internal SingleInstance? SingleInstance { get; init; }

    public override void Initialize()
    {
        AddTheme(this);
        // Only the desktop app reads the user's settings and keyring; the tests' app is another class. macOS builds its
        // application menu while the app starts up, and a menu set later leaves Avalonia's own in place, with its
        // "About Avalonia" item.
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime)
        {
            _appSession = new AppSession(SettingsStore.ForCurrentUser(), Task.Run(CredentialStores.CreateForCurrentPlatform));
            // The language is set before any text is shown, so the first window is drawn in it.
            Loc.SetCulture(Loc.Resolve(_appSession.Settings.Language));
            NativeMenu.SetMenu(this, AppMenu.CreateApplicationMenu(_appSession));
        }
    }

    /// <summary>Gives <paramref name="app"/> the app's name, styles and resources, as the tests' app takes them too.</summary>
    internal static void AddTheme(Application app)
    {
        app.Name = "Polhem MD";
        app.Styles.Add(AppTheme.CreateFluentTheme());
        app.Styles.Add(new ChatTheme());
        app.Resources.MergedDictionaries.Add(AppTheme.CreateResources());
        app.Styles.Add(new Style(x => x.Is<Window>())
        {
            Setters =
            {
                new Setter(TemplatedControl.FontSizeProperty, AppTheme.FontSize),
                new Setter(Window.IconProperty, new WindowIcon(AppTheme.AppIcon)),
            },
        });
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && _appSession is not null)
        {
            _appSession.ApplyTheme();
            desktop.ShutdownMode = ShutdownMode.OnLastWindowClose;

            desktop.ShutdownRequested += (_, _) => _appSession.OnQuitting();

            _ = _appSession.StartAsync(desktop.Args ?? []);
            _appSession.DefaultApp = Associations.DefaultApps.ForCurrentPlatform();
            if (_appSession.DefaultApp is { } defaultApp)
            {
                // An app made the default earlier and moved since is registered at its new path, off the UI thread.
                _ = Task.Run(defaultApp.Refresh);
            }
            _appSession.StartUpdateChecks();
            SingleInstance?.Listen(paths =>
            {
                Dispatcher.UIThread.Post(() => _ = _appSession.OnStartedAgainAsync(paths));
                return Task.CompletedTask;
            });
            if (TryGetFeature(typeof(IActivatableLifetime)) is IActivatableLifetime activatable)
            {
                activatable.Activated += (sender, e) => _ = _appSession.OnActivatedAsync(e);
            }
        }
        base.OnFrameworkInitializationCompleted();
    }
}
