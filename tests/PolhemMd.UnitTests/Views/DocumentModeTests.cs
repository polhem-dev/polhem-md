using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

/// <summary>Read and Edit, the preview beside the editor, and what each shows.</summary>
public sealed class DocumentModeTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "Only the preview shows in a reader with a table of contents, whose pin is remembered, and beside the editor it does not")]
    public void PreviewOutline()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.ActiveDocument.Editor.Markdown = "# One\n\ntext\n\n## Two\n\nmore\n";
        window.SetMode(DocumentMode.Edit);
        Assert.False(window.ActiveDocument.PreviewHasOutline);

        window.SetMode(DocumentMode.Read);
        Assert.True(window.ActiveDocument.PreviewHasOutline);
        Assert.True(window.ActiveDocument.Reader.IsVisible);
        Assert.Equal("Contents", window.ActiveDocument.Reader.OutlineLabel);
        window.ActiveDocument.Reader.OutlinePinned = true;
        Assert.True(appSession.Settings.PinOutline);

        window.SetMode(DocumentMode.Edit);
        Assert.False(window.ActiveDocument.PreviewHasOutline);
        Assert.False(window.ActiveDocument.Reader.IsVisible);
        window.Close();

        var second = appSession.NewWindow();
        second.SetMode(DocumentMode.Read);
        Assert.True(second.ActiveDocument.Reader.OutlinePinned);
        second.Close();
    }

    [AvaloniaFact(DisplayName = "The preview's bars keep clear of the split button while it floats over the preview, and use the whole width otherwise")]
    public void BarsClearOfSplitButton()
    {
        var appSession = NewAppSession();
        appSession.Settings.SplitPreview = true;
        var window = appSession.NewWindow();
        var whole = PolhemMd.Theme.AppTheme.Space3;

        window.SetMode(DocumentMode.Edit);
        Assert.True(window.ActiveDocument.PreviewBarsRightPadding > whole + PolhemMd.Theme.IconButtonLook.Size);

        window.ToggleSplitPreview();
        Assert.Equal(whole, window.ActiveDocument.PreviewBarsRightPadding);

        window.ToggleSplitPreview();
        window.SetMode(DocumentMode.Read);
        Assert.Equal(whole, window.ActiveDocument.PreviewBarsRightPadding);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Beside the editor, a short document's preview takes the whole reading column, centred in a wide pane, so its text starts where a long one's does")]
    public void ShortPreviewKeepsColumn()
    {
        var appSession = NewAppSession();
        appSession.Settings.SplitPreview = true;
        var window = appSession.NewWindow();
        window.Width = 2400;
        window.SetMode(DocumentMode.Edit);
        window.ActiveDocument.Editor.Markdown = "# Hi\n\nOne line.\n";
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        var viewer = window.ActiveDocument.Viewer;
        var pane = Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<Avalonia.Controls.ScrollViewer>(viewer)!;
        var left = Avalonia.VisualExtensions.TranslatePoint(viewer, default, pane)!.Value.X;
        Assert.Equal(PolhemMd.Theme.PreviewColumn.TextMaxWidth, viewer.Bounds.Width, 0.5);
        Assert.Equal((pane.Bounds.Width - viewer.Bounds.Width) / 2, left, 0.5);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Moving the preview into the reader and back keeps the place being read")]
    public async Task PreviewKeepsPlace()
    {
        var path = _temp.File("long.md", string.Concat(Enumerable.Range(1, 120).Select(i => $"## Heading {i}\n\nParagraph {i}.\n\n")));
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.Show();
        await window.ActiveDocument.LoadFileAsync(path);
        window.SetMode(DocumentMode.Edit);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var middle = window.ActiveDocument.Editor.Markdown!.IndexOf("## Heading 60", StringComparison.Ordinal);
        window.ActiveDocument.ScrollPreviewTo(middle);
        Dispatcher.UIThread.RunJobs();

        window.SetMode(DocumentMode.Read);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.ActiveDocument.Reader.ScrollViewer!.Offset.Y > 0, "the reader starts at the top");

        window.SetMode(DocumentMode.Edit);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.ActiveDocument.Editor.FirstVisibleSourceOffset > 0, "the editor went back to the top");
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A new, empty document shows the welcome in the preview, until there is text or a file")]
    public async Task Welcome()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        Assert.True(window.ActiveDocument.ShowsWelcome);

        window.ActiveDocument.Editor.Markdown = "# Notes";
        Assert.False(window.ActiveDocument.ShowsWelcome);
        window.ActiveDocument.Editor.Markdown = string.Empty;
        Assert.True(window.ActiveDocument.ShowsWelcome);

        await window.ActiveDocument.LoadFileAsync(_temp.File("empty.md", string.Empty));
        Assert.False(window.ActiveDocument.ShowsWelcome);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The welcome asks to start typing only while the editor shows")]
    public void WelcomeTypingHint()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();

        window.SetMode(DocumentMode.Edit);
        Assert.True(window.ActiveDocument.WelcomeAsksToType);
        window.SetMode(DocumentMode.Read);
        Assert.False(window.ActiveDocument.WelcomeAsksToType);
        window.SetMode(DocumentMode.Edit);
        window.ToggleSplitPreview();
        Assert.True(window.ActiveDocument.WelcomeAsksToType);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The welcome names the version running")]
    public void WelcomeVersion()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();

        Assert.Equal($"Version {PolhemMd.Updates.AppVersion.Text}", window.ActiveDocument.WelcomeVersion);
        Assert.NotEmpty(PolhemMd.Updates.AppVersion.Text);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The window switches between Read and Edit with Cmd+E, and the mode is remembered")]
    public void SwitchesMode()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();

        window.SetMode(DocumentMode.Read);
        Assert.Equal(DocumentMode.Read, window.Mode);
        Assert.Equal(DocumentMode.Read, appSession.Settings.Mode);
        Assert.True(window.ActiveDocument.Reader.IsVisible);
        Assert.False(window.ActiveDocument.Editor.IsEffectivelyVisible);

        window.ToggleMode();
        Assert.Equal(DocumentMode.Edit, window.Mode);
        Assert.Equal(DocumentMode.Edit, appSession.Settings.Mode);
        Assert.True(window.ActiveDocument.Editor.IsEffectivelyVisible);
        Assert.Contains(window.KeyBindings, b => b.Gesture == DocumentWindow.ModeGesture);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Each tab shows the preview beside the editor or not, and a new tab takes the last choice")]
    public void SplitPreviewPerTab()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        var first = window.ActiveDocument;
        Assert.True(first.SplitPreview);

        window.ToggleSplitPreview();
        Assert.False(first.SplitPreview);
        Assert.False(appSession.Settings.SplitPreview);
        var second = window.NewTab();
        Assert.False(second.SplitPreview);

        window.ToggleSplitPreview();
        Assert.True(second.SplitPreview);
        window.ShowTab(first);
        Assert.False(first.SplitPreview);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Showing the preview beside the editor from Read switches to Edit")]
    public void SplitPreviewFromRead()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        window.SetMode(DocumentMode.Read);
        var split = window.ActiveDocument.SplitPreview;

        window.ToggleSplitPreview();
        Assert.Equal(DocumentMode.Edit, window.Mode);
        Assert.Equal(split, window.ActiveDocument.SplitPreview);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A first run shows only the preview, with the welcome, and no empty editor beside it")]
    public void FirstRun()
    {
        var appSession = NewAppSession(firstRun: true);
        var window = appSession.NewWindow();

        Assert.Equal(DocumentMode.Read, window.Mode);
        Assert.True(window.ActiveDocument.ShowsWelcome);
        Assert.False(window.ActiveDocument.WelcomeAsksToType);
        window.Close();
    }

    /// <summary>
    /// An app session whose windows open in Edit, with the preview beside the editor; or, with <paramref name="firstRun"/>,
    /// one with the settings of a first run.
    /// </summary>
    private AppSession NewAppSession(bool firstRun = false)
    {
        var appSession = new AppSession(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        if (!firstRun)
        {
            appSession.Settings.Mode = DocumentMode.Edit;
        }
        return appSession;
    }
}
