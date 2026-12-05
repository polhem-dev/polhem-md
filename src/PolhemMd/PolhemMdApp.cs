using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Styling;
using Polhem.Chat.Avalonia;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Views;
using PolhemMd.Theme;

namespace PolhemMd;

public sealed class PolhemMdApp : Application
{
    private Workspace? _workspace;

    public override void Initialize()
    {
        AddTheme(this);
        // Only the desktop app reads the user's settings and keyring; the tests' app is another class. macOS builds its
        // application menu while the app starts up, and a menu set later leaves Avalonia's own in place, with its
        // "About Avalonia" item.
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime)
        {
            _workspace = new Workspace(SettingsStore.ForCurrentUser(), Task.Run(CredentialStores.CreateForCurrentPlatform));
            // The language is set before any text is shown, so the first window is drawn in it.
            Loc.SetCulture(Loc.Resolve(_workspace.Settings.Language));
            NativeMenu.SetMenu(this, AppMenu.CreateApplicationMenu(_workspace));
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
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && _workspace is not null)
        {
            _workspace.ApplyTheme();
            desktop.ShutdownMode = ShutdownMode.OnLastWindowClose;

            desktop.ShutdownRequested += (_, _) => _workspace.OnQuitting();

            _ = _workspace.StartAsync(desktop.Args ?? []);
            _workspace.StartUpdateChecks();
            if (TryGetFeature(typeof(IActivatableLifetime)) is IActivatableLifetime activatable)
            {
                activatable.Activated += (_, e) => _ = _workspace.OnActivatedAsync(e);
            }
        }
        base.OnFrameworkInitializationCompleted();
    }
}
