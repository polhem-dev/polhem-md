using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

/// <summary>The single-view UI's document page while editing: the mode button, the save state and the editor's menu.</summary>
public sealed class SingleViewEditingTests : IDisposable
{
    private const string Text = "# Notes\n\nOne.\n";

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "The pencil in the top bar edits the document and the book reads it again")]
    public async Task ModeButton()
    {
        var (window, main, _) = Show();
        var page = await OpenAsync(main);
        Assert.Equal(DocumentMode.Read, page.Mode);
        Assert.True(page.EditButton.IsVisible);
        Assert.False(page.ReadButton.IsVisible);
        Assert.False(page.View.ShowsEditor);

        Dialogs.Click(page.EditButton);

        Assert.Equal(DocumentMode.Edit, page.Mode);
        Assert.Equal(DocumentMode.Edit, main.Mode);
        Assert.False(page.EditButton.IsVisible);
        Assert.True(page.ReadButton.IsVisible);
        Assert.True(page.View.ShowsEditor);
        Assert.True(page.View.Editor.ShowToolbar);
        Assert.False(page.View.ShowsOwnSplitButton);

        Dialogs.Click(page.ReadButton);

        Assert.Equal(DocumentMode.Read, page.Mode);
        Assert.True(page.View.ShowsPreview);
        Assert.False(page.View.ShowsEditor);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A phone shows the editor alone, and a tablet the preview beside it with the split button to hide it")]
    public async Task SplitOnlyWhenWide()
    {
        var (window, main, appSession) = Show();
        appSession.Settings.SplitPreview = true;
        var page = await OpenAsync(main);
        page.SetMode(DocumentMode.Edit);

        Assert.False(page.SplitButton.IsVisible);
        Assert.True(page.View.ShowsEditor);
        Assert.False(page.View.ShowsPreview);

        window.Width = 1024;
        Dispatcher.UIThread.RunJobs();

        Assert.True(page.SplitButton.IsVisible);
        Assert.True(page.SplitButton.IsChecked);
        Assert.True(page.View.ShowsPreview);

        Dialogs.Click(page.SplitButton);

        Assert.False(page.View.ShowsPreview);
        Assert.False(page.SplitButton.IsChecked);
        Assert.False(appSession.Settings.SplitPreview);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "While editing, the name has the save state under it, and auto save writes the change")]
    public async Task SaveState()
    {
        var (window, main, _) = Show();
        var page = await OpenAsync(main);
        Assert.Null(page.StatusText);

        page.SetMode(DocumentMode.Edit);
        Assert.Equal(Loc.T(nameof(Strings.Document_Saved)), page.StatusText);
        Assert.False(page.SaveButton.IsVisible);

        page.View.Editor.Markdown = "# Notes\n\nTwo.\n";
        Assert.Equal(Loc.T(nameof(Strings.Document_Saving)), page.StatusText);

        page.View.FlushAutoSave();
        Assert.Equal("# Notes\n\nTwo.\n", File.ReadAllText(page.View.Document.Path!));
        Assert.Equal(Loc.T(nameof(Strings.Document_Saved)), page.StatusText);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "With auto save off, editing shows Edited and a Save button that writes the file")]
    public async Task SaveButton()
    {
        var (window, main, appSession) = Show();
        appSession.Settings.AutoSave = false;
        var page = await OpenAsync(main);
        page.SetMode(DocumentMode.Edit);
        Assert.True(page.SaveButton.IsVisible);

        page.View.Editor.Markdown = "changed\n";
        Assert.Equal(Loc.T(nameof(Strings.Document_Edited)), page.StatusText);

        Dialogs.Click(page.SaveButton);
        await SettleAsync(() => !page.View.Document.IsDirty);

        Assert.Equal("changed\n", File.ReadAllText(page.View.Document.Path!));
        Assert.Equal(Loc.T(nameof(Strings.Document_Saved)), page.StatusText);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Going back with changes auto save does not write asks first, and Cancel stays on the page")]
    public async Task AsksBeforeLeaving()
    {
        var (window, main, appSession) = Show();
        appSession.Settings.AutoSave = false;
        var page = await OpenAsync(main);
        page.SetMode(DocumentMode.Edit);
        page.View.Editor.Markdown = "changed\n";

        var back = main.Pages.PopAsync();
        await SettleAsync(() => main.Overlay.IsShowing);
        Dialogs.Click(Dialogs.All<Button>(main.Overlay).Last());
        await back;

        Assert.Same(page, main.Pages.CurrentPage);
        Assert.True(page.View.Document.IsDirty);

        back = main.Pages.PopAsync();
        await SettleAsync(() => main.Overlay.IsShowing);
        Dialogs.Click(Dialogs.All<Button>(main.Overlay).First());
        await back;

        Assert.IsType<HomePage>(main.Pages.CurrentPage);
        Assert.Equal("changed\n", File.ReadAllText(Path.Combine(_temp.Path, "notes.md")));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The editor's context menu holds Edit with AI, the clipboard commands and the selection commands, which select the text")]
    public async Task EditorMenu()
    {
        var (window, main, _) = Show();
        var page = await OpenAsync(main);
        page.SetMode(DocumentMode.Edit);
        var editor = page.View.Editor;
        var items = editor.ContextMenu!.Items.OfType<MenuItem>().ToList();
        void Click(string name) =>
            items.Single(i => Equals(i.Header, Loc.T(name))).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));

        Assert.Equal(
            new[]
            {
                Strings.MenuItem_EditWithAi, Strings.MenuItem_Cut, Strings.MenuItem_Copy, Strings.MenuItem_Paste,
                Strings.MenuItem_SelectAll, Strings.MenuItem_ExpandSelection, Strings.MenuItem_ShrinkSelection,
            }.Select(k => Loc.T(k)),
            items.Select(i => i.Header as string));

        Click(nameof(Strings.MenuItem_SelectAll));
        Assert.Equal(Text, editor.SelectedText);

        editor.Select(10, 0);
        Click(nameof(Strings.MenuItem_ExpandSelection));
        Assert.Equal("One", editor.SelectedText);
        Click(nameof(Strings.MenuItem_ShrinkSelection));
        Assert.Equal((10, 0), (editor.SelectionStart, editor.SelectionLength));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A document with no file cannot be edited from its page")]
    public void ReadOnlyWithoutDocument()
    {
        var (window, main, appSession) = Show();
        var page = new DocumentPage(main, appSession, "blank");

        page.SetMode(DocumentMode.Edit);

        Assert.Equal(DocumentMode.Read, page.Mode);
        Assert.False(page.EditButton.IsVisible);
        page.View.Dispose();
        window.Close();
    }

    private async Task<DocumentPage> OpenAsync(MainView main)
    {
        var file = Path.Combine(_temp.Path, "notes.md");
        File.WriteAllText(file, Text);
        await main.OpenLocalFileAsync(file);
        for (var i = 0; i < 400; i++)
        {
            Dispatcher.UIThread.RunJobs();
            if (!main.Pages.IsNavigating && main.Pages.CurrentPage is DocumentPage { View.IsBlank: false } page)
            {
                return page;
            }
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
        throw new TimeoutException("No document was read.");
    }

    private static async Task SettleAsync(Func<bool> done)
    {
        for (var i = 0; i < 400 && !done(); i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
        Assert.True(done());
    }

    private (Window Window, MainView Main, AppSession AppSession) Show()
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()))
        {
            // No test reaches the web.
            Http = new FakeHttpHandler().Client(),
        };
        var main = new MainView(appSession);
        var window = new Window { Width = 390, Height = 844, Content = main };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, main, appSession);
    }
}
