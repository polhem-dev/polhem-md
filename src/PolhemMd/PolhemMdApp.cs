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
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _workspace = new Workspace(
                SettingsStore.ForCurrentUser(),
                Task.Run(CredentialStores.CreateForCurrentPlatform));
            _workspace.ApplyTheme();
            desktop.ShutdownMode = ShutdownMode.OnLastWindowClose;
            NativeMenu.SetMenu(this, AppMenu.CreateApplicationMenu(_workspace));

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
