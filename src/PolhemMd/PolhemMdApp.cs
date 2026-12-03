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
        Name = "Polhem MD";
        Styles.Add(AppTheme.CreateFluentTheme());
        Styles.Add(new ChatTheme());
        Resources.MergedDictionaries.Add(AppTheme.CreateResources());
        Styles.Add(new Style(x => x.Is<Window>())
        {
            Setters =
            {
                new Setter(TemplatedControl.FontSizeProperty, AppTheme.FontSize),
                new Setter(Window.IconProperty, new WindowIcon(AppTheme.AppIcon)),
            },
        });
        // Only the desktop app reads the user's settings and keyring; the tests' headless app does not. macOS builds its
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

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && _workspace is not null)
        {
            _workspace.ApplyTheme();
            desktop.ShutdownMode = ShutdownMode.OnLastWindowClose;

            desktop.ShutdownRequested += (_, _) => _workspace.OnQuitting();

            var files = (desktop.Args ?? []).Where(File.Exists).ToList();
            if (!_workspace.RestoreWindows() && files.Count == 0)
            {
                _workspace.NewWindow();
            }
            foreach (var file in files)
            {
                _ = _workspace.OpenFileAsync(file, null);
            }
        }
        base.OnFrameworkInitializationCompleted();
    }
}
