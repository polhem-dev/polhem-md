using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using PolhemMd.GitHub;

namespace PolhemMd.Views;

/// <summary>
/// A desktop window that holds a <see cref="DocumentWorkbench"/>, with what only a window has: the menu bar, the
/// window's title, the newer version in the status bar, and the question about unsaved changes before it closes.
/// </summary>
internal sealed partial class DocumentWindow : Window, IWorkbenchHost
{
    private readonly AppSession _appSession;
    private bool _closeConfirmed;

    public DocumentWindow(AppSession appSession)
    {
        _appSession = appSession;
        Width = 1200;
        Height = 800;
        MinWidth = 480;
        MinHeight = 320;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var mac = OperatingSystem.IsMacOS();
        Workbench = new DocumentWorkbench(appSession, this, CreateUpdateControl(), toolbarIsTitleBar: mac);
        var root = new DockPanel();
        var menu = AppMenu.CreateWindowMenu(this, appSession);
        NativeMenu.SetMenu(this, menu);
        if (!mac)
        {
            var menuBar = new NativeMenuBar();
            DockPanel.SetDock(menuBar, Dock.Top);
            root.Children.Add(menuBar);
            AppMenu.BindShortcuts(this, menu);
        }
        root.Children.Add(Workbench);
        Content = root;
        if (mac)
        {
            ExtendClientAreaToDecorationsHint = true;
            ExtendClientAreaTitleBarHeightHint = Workbench.Toolbar.Child!.Height;
        }

        Deactivated += (_, _) => Workbench.OnHostDeactivated();
        Activated += (_, _) => Workbench.OnHostActivated();
        Closing += OnClosing;
        Closed += (_, _) => Workbench.Dispose();
    }

    /// <summary>The documents, the sidebar, the chat and the bars around them.</summary>
    public DocumentWorkbench Workbench { get; }

    /// <inheritdoc/>
    public Task<TResult> ShowAsync<TResult>(DialogForm<TResult> form) => DialogWindow.ShowAsync(this, form);

    /// <inheritdoc/>
    public Task<GitHubRepository?> PickRepositoryAsync() =>
        GitHubRepositoryDialog.ShowAsync(
            this,
            _appSession.GitHubSession,
            () => _appSession.GitHubClient,
            () => _appSession.ShowConnection(this, ConnectionService.GitHub));

    /// <inheritdoc/>
    public void OnTitleChanged(string title) => Title = OperatingSystem.IsMacOS() ? title : $"{title} - Polhem MD";

    /// <summary>Asks about the changes of every tab that has some, as closing each tab would, before the window closes.</summary>
    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_closeConfirmed)
        {
            return;
        }
        var asking = Workbench.Tabs.Where(t => t.HasChangesToAskAbout()).ToList();
        if (asking.Count == 0)
        {
            return;
        }
        e.Cancel = true;
        foreach (var tab in asking)
        {
            Workbench.ShowTab(tab);
            if (!await tab.ConfirmCloseAsync())
            {
                return;
            }
        }
        _closeConfirmed = true;
        Close();
    }
}
