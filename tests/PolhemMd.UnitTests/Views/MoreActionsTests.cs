using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PolhemMd.Credentials;
using PolhemMd.Folders;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

/// <summary>
/// What the wide layout of a page offers in place of the desktop's menu bar: the toolbar's More actions menu and the
/// menu's keys (polhem-dev/polhem-md#342).
/// </summary>
public sealed class MoreActionsTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "On the desktop the menu bar holds these commands, so the toolbar has no More actions button")]
    public void NoButtonWithMenuBar()
    {
        var appSession = new AppSession(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        var window = appSession.NewWindow();
        Assert.Null(window.Workbench.MoreActionsButton);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The More actions menu names its groups and shows the formatting bar and the split preview as they are when it opens")]
    public void MenuShowsState()
    {
        using var session = NewSession();
        var window = Host(session);
        var workbench = session.View.Workbench;
        workbench.SetMode(DocumentMode.Edit);

        var flyout = Open(workbench);
        Assert.Contains(Loc.T(nameof(Strings.Menu_File)), Headers(flyout));
        Assert.Contains(Loc.T(nameof(Strings.Menu_Edit)), Headers(flyout));
        Assert.Contains(Loc.T(nameof(Strings.Menu_View)), Headers(flyout));
        Assert.False(Item(flyout, nameof(Strings.Menu_File)).IsEnabled);
        Assert.Equal(workbench.ShowsFormattingBar, Item(flyout, nameof(Strings.Action_ToggleFormattingBar)).IsChecked);
        Assert.Equal(workbench.ActiveDocument.SplitPreview, Item(flyout, nameof(Strings.View_SplitPreview)).IsChecked);

        var shown = workbench.ShowsFormattingBar;
        Pick(Item(flyout, nameof(Strings.Action_ToggleFormattingBar)));
        Assert.NotEqual(shown, workbench.ShowsFormattingBar);
        flyout = Open(workbench);
        Assert.Equal(workbench.ShowsFormattingBar, Item(flyout, nameof(Strings.Action_ToggleFormattingBar)).IsChecked);

        var split = workbench.ActiveDocument.SplitPreview;
        Pick(Item(flyout, nameof(Strings.View_SplitPreview)));
        Assert.NotEqual(split, workbench.ActiveDocument.SplitPreview);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Find and Replace in the More actions menu open the editor's find bar in Edit")]
    public void MenuFindsInEditor()
    {
        using var session = NewSession();
        var window = Host(session);
        var workbench = session.View.Workbench;
        workbench.SetMode(DocumentMode.Edit);
        workbench.ActiveDocument.Editor.Markdown = "hello";

        Pick(Item(Open(workbench), nameof(Strings.MenuItem_Replace)));
        Assert.True(workbench.ActiveDocument.Editor.IsReplaceOpen);

        workbench.ActiveDocument.Editor.CloseFind();
        Pick(Item(Open(workbench), nameof(Strings.MenuItem_FindInFolder)));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Open Recent lists the recent workspaces and documents, is disabled while there are none, and Clear Menu empties it")]
    public async Task RecentList()
    {
        using var session = NewSession();
        var window = Host(session);
        var workbench = session.View.Workbench;

        var recent = Item(Open(workbench), nameof(Strings.MenuItem_OpenRecent));
        Assert.False(recent.IsEnabled);

        var file = _temp.File("notes.md", "# Notes\n");
        session.Settings.RecentDocuments.Add(new RecentDocument { Path = file });
        session.Settings.RecentWorkspaces.Add(new SavedWorkspace { Folder = _temp.Path });
        recent = Item(Open(workbench), nameof(Strings.MenuItem_OpenRecent));
        Assert.True(recent.IsEnabled);
        var entries = recent.Items.OfType<MenuItem>().ToList();
        Assert.Equal(3, entries.Count);

        // A document of the list opens in a tab of the workbench.
        Pick(entries[1]);
        await UntilAsync(() => workbench.Tabs.Any(t => t.DocumentPath is { } p && FilePaths.AreEqual(p, file)));

        Pick(entries[2]);
        Assert.Empty(session.Settings.RecentDocuments);
        Assert.Empty(session.Settings.RecentWorkspaces);
        Assert.False(Item(Open(workbench), nameof(Strings.MenuItem_OpenRecent)).IsEnabled);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A recent file handed over without a path that cannot be reached again is said so and taken off the list")]
    public async Task RecentStoredFileGone()
    {
        using var session = NewSession();
        var window = Host(session);
        var gone = new RecentDocument { StoredBookmark = "gone", StoredName = "gone.md" };
        session.Settings.RecentDocuments.Add(gone);

        var opening = session.View.Workbench.OpenRecentDocumentAsync(gone);
        await UntilAsync(() => session.View.Overlay.IsShowing);
        var ok = session.View.Overlay.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && b.Content as string == Loc.T(nameof(Strings.Action_OK)));
        ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await opening;

        Assert.Empty(session.Settings.RecentDocuments);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The page binds the menu bar's keys: find and replace in the editor, the panels, the split preview and the settings")]
    public void MenuKeys()
    {
        using var session = NewSession();
        var window = Host(session);
        var workbench = session.View.Workbench;
        workbench.SetMode(DocumentMode.Edit);
        workbench.ActiveDocument.Editor.Markdown = "hello";
        workbench.ActiveDocument.FocusEditor();
        Dispatcher.UIThread.RunJobs();

        window.KeyPressQwerty(PhysicalKey.F, CommandKey);
        Assert.True(workbench.ActiveDocument.Editor.IsFindOpen);
        workbench.ActiveDocument.Editor.CloseFind();
        workbench.ActiveDocument.FocusEditor();

        // Replace is Option+Cmd+F on macOS and Ctrl+H on Windows and Linux.
        if (OperatingSystem.IsMacOS())
        {
            window.KeyPressQwerty(PhysicalKey.F, CommandKey | RawInputModifiers.Alt);
        }
        else
        {
            window.KeyPressQwerty(PhysicalKey.H, CommandKey);
        }
        Assert.True(workbench.ActiveDocument.Editor.IsReplaceOpen);
        workbench.ActiveDocument.Editor.CloseFind();
        workbench.ActiveDocument.FocusEditor();

        var split = workbench.ActiveDocument.SplitPreview;
        window.KeyPressQwerty(PhysicalKey.P, CommandKey | RawInputModifiers.Alt);
        Assert.NotEqual(split, workbench.ActiveDocument.SplitPreview);

        var chat = workbench.ShowsChat;
        window.KeyPressQwerty(PhysicalKey.J, CommandKey | RawInputModifiers.Shift);
        Assert.NotEqual(chat, workbench.ShowsChat);
        workbench.ActiveDocument.FocusEditor();

        var sidebar = workbench.ShowsSidebar;
        window.KeyPressQwerty(PhysicalKey.L, CommandKey | RawInputModifiers.Shift);
        Assert.NotEqual(sidebar, workbench.ShowsSidebar);

        window.KeyPressQwerty(PhysicalKey.F, CommandKey | RawInputModifiers.Shift);
        window.KeyPressQwerty(PhysicalKey.BracketLeft, CommandKey);
        window.KeyPressQwerty(PhysicalKey.BracketRight, CommandKey);

        workbench.ActiveDocument.FocusEditor();
        window.KeyPressQwerty(PhysicalKey.Comma, CommandKey);
        Dispatcher.UIThread.RunJobs();
        Assert.NotNull(session.View.Settings);
        window.Close();
    }

    private static RawInputModifiers CommandKey => OperatingSystem.IsMacOS() ? RawInputModifiers.Meta : RawInputModifiers.Control;

    /// <summary>Opens the More actions menu, which fills it as it opens.</summary>
    private static MenuFlyout Open(DocumentWorkbench workbench)
    {
        var button = Assert.IsType<PolhemMd.Theme.IconButton>(workbench.MoreActionsButton);
        var flyout = Assert.IsType<MenuFlyout>(button.Flyout);
        flyout.Hide();
        flyout.ShowAt(button);
        Dispatcher.UIThread.RunJobs();
        return flyout;
    }

    private static IEnumerable<string?> Headers(MenuFlyout flyout) => flyout.Items.OfType<MenuItem>().Select(i => i.Header as string);

    private static MenuItem Item(MenuFlyout flyout, string key) =>
        flyout.Items.OfType<MenuItem>().Single(i => i.Header as string == Loc.T(key));

    private static void Pick(MenuItem item)
    {
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task UntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5);
        }
        Assert.True(condition());
    }

    private WorkbenchSession NewSession() =>
        new(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()), NoFolderBookmarks.Instance);

    private static Window Host(WorkbenchSession session)
    {
        var window = new Window { Width = 1200, Height = 800, Content = session.Show() };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }
}
