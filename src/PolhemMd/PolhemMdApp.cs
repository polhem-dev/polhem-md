using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Polhem.Chat.Avalonia;
using PolhemMd.Credentials;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd;

public sealed class PolhemMdApp : Application
{
    private Workspace? _workspace;

    public override void Initialize()
    {
        Name = "Polhem MD";
        Styles.Add(new FluentTheme());
        Styles.Add(new ChatTheme());
        // macOS builds its application menu while the app starts up; a menu set later leaves Avalonia's own in place,
        // with its "About Avalonia" item.
        _workspace = new Workspace(SettingsStore.ForCurrentUser(), Task.Run(CredentialStores.CreateForCurrentPlatform));
        NativeMenu.SetMenu(this, AppMenu.CreateApplicationMenu(_workspace));
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && _workspace is not null)
        {
            _workspace.ApplyTheme();
            desktop.ShutdownMode = ShutdownMode.OnLastWindowClose;

            var files = (desktop.Args ?? []).Where(File.Exists).ToList();
            if (files.Count == 0)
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
