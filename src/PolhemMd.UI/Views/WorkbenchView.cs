using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using PolhemMd.GitHub;
using PolhemMd.Localization;

namespace PolhemMd.Views;

/// <summary>
/// Holds a <see cref="DocumentWorkbench"/> over a whole page, as in a wide browser window: the dialogs, the settings
/// and the repository picker show as cards over it, where the desktop gives each a window of its own.
/// </summary>
internal sealed class WorkbenchView : UserControl, IWorkbenchHost, IDisposable
{
    private readonly AppSessionBase _appSession;
    private readonly OverlayLayer _overlay = new();
    private readonly Action<string>? _showTitle;
    private SettingsSheet? _settings;

    /// <param name="appSession">The app's session.</param>
    /// <param name="showTitle">Shows the workbench's title where the page has one, such as the browser's tab.</param>
    public WorkbenchView(AppSessionBase appSession, Action<string>? showTitle = null)
    {
        _appSession = appSession;
        _showTitle = showTitle;
        Workbench = new DocumentWorkbench(appSession, this);
        Content = new Panel { Children = { Workbench, _overlay } };
        BindMenuKeys();
    }

    /// <summary>
    /// Binds the keys of the desktop's menu bar, which the page does not have (polhem-dev/polhem-md#342). Cmd+N, Cmd+W
    /// and Cmd+T are left out: the browser keeps them for its own windows and tabs.
    /// </summary>
    private void BindMenuKeys()
    {
        void Bind(KeyGesture gesture, Action action) => KeyBindings.Add(new KeyBinding { Gesture = gesture, Command = new RelayCommand(action) });

        Bind(Shortcuts.Save, () => _ = Workbench.ActiveDocument.SaveAsync());
        Bind(Shortcuts.Command(Key.S, shift: true), () => _ = Workbench.ActiveDocument.SaveAsAsync());
        Bind(Shortcuts.Command(Key.O), () => _ = Workbench.OpenAsync());
        Bind(Shortcuts.Command(Key.O, shift: true), () => _ = Workbench.OpenFolderAsync());
        Bind(Shortcuts.Command(Key.L), () => _ = Workbench.OpenAddressAsync());
        Bind(Shortcuts.ExpandSelection, Workbench.ExpandSelection);
        Bind(Shortcuts.ShrinkSelection, Workbench.ShrinkSelection);
        Bind(Shortcuts.Command(Key.F), Workbench.Find);
        Bind(Shortcuts.Replace, Workbench.Replace);
        Bind(DocumentWorkbench.FindInFolderGesture, Workbench.FindInFolder);
        Bind(Shortcuts.SplitPreview, Workbench.ToggleSplitPreview);
        Bind(Shortcuts.Command(Key.L, shift: true), Workbench.ToggleSidebar);
        Bind(Shortcuts.ToggleChat, Workbench.ToggleChat);
        Bind(Shortcuts.Command(Key.J), () => Workbench.ActiveDocument.EditWithAi());
        Bind(Shortcuts.Command(Key.OemOpenBrackets), Workbench.GoBack);
        Bind(Shortcuts.Command(Key.OemCloseBrackets), Workbench.GoForward);
        Bind(Shortcuts.Command(Key.OemComma), () => ShowSettings());
    }

    /// <summary>The documents, the sidebar, the chat and the bars around them.</summary>
    public DocumentWorkbench Workbench { get; }

    /// <summary>Where the dialogs show.</summary>
    internal OverlayLayer Overlay => _overlay;

    /// <summary>The settings, while they show.</summary>
    internal SettingsSheet? Settings => _settings;

    /// <inheritdoc/>
    public ILauncher Launcher => TopLevel.GetTopLevel(this)?.Launcher ?? throw new InvalidOperationException("The workbench view is not shown.");

    /// <inheritdoc/>
    public Task<TResult> ShowAsync<TResult>(DialogForm<TResult> form) => _overlay.ShowAsync(form);

    /// <inheritdoc/>
    public async Task<GitHubRepository?> PickRepositoryAsync()
    {
        var picker = new RepositoryPicker(_appSession.GitHubSession, () => _appSession.GitHubClient, _appSession.GitHubByToken) { Height = 440 };
        var form = new DialogForm<GitHubRepository?>(Loc.T(nameof(Strings.Repository_Title)), 460, null) { Content = picker };
        picker.Finished += (_, _) => form.Close(picker.Result);
        picker.AttachedToVisualTree += (_, _) => _ = picker.LoadAsync();
        var repository = await ShowAsync(form);
        if (picker.SettingsRequested)
        {
            ShowConnection(ConnectionService.GitHub);
        }
        return repository;
    }

    /// <summary>The page has no window to bring forward.</summary>
    public void Activate()
    {
    }

    /// <inheritdoc/>
    public void OnTitleChanged(string title) => _showTitle?.Invoke(title);

    /// <summary>Shows the settings over the workbench, on <paramref name="page"/> when one is given.</summary>
    /// <returns>The settings shown.</returns>
    public SettingsSheet ShowSettings(SettingsPage? page = null)
    {
        if (_settings is null)
        {
            var sheet = new SettingsSheet(_appSession, [], closeButton: true) { Height = 560 };
            var form = new DialogForm<bool>(Loc.T(nameof(Strings.Settings_Title)), 680, false) { Content = sheet };
            sheet.CloseRequested += (_, _) => form.Close(true);
            _settings = sheet;
            _ = CloseSettingsAfterAsync(form, sheet);
        }
        if (page is { } shown)
        {
            _settings.SelectPage(shown);
        }
        return _settings;
    }

    /// <summary>Shows the settings at a service's card on the Connections page, where it is connected again.</summary>
    public void ShowConnection(ConnectionService service) => ShowSettings(SettingsPage.Connections).Connections.Open(service);

    private async Task CloseSettingsAfterAsync(DialogForm<bool> form, SettingsSheet sheet)
    {
        await ShowAsync(form);
        sheet.Detach();
        _settings = null;
    }

    /// <inheritdoc/>
    public void Dispose() => Workbench.Dispose();
}
