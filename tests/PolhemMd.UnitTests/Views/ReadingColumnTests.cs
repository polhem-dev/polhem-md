using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class ReadingColumnTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "The reading width is Standard by default, 50 ems of text in the editor and the reader alike")]
    public void StandardByDefault()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        var document = window.Workbench.ActiveDocument;

        Assert.Equal(ReadingWidth.Standard, appSession.Settings.ReadingWidth);
        Assert.Equal(750, document.Editor.TextMaxWidth);
        Assert.Equal(750, document.Reader.TextMaxWidth);
        Assert.Equal(PreviewColumn.TextPadding, document.Reader.TextPadding);
        window.Close();
    }

    [AvaloniaTheory(DisplayName = "The reading width chosen in Settings is saved, and an open document's editor and reader take it at once")]
    [InlineData(nameof(Strings.ReadingWidth_Wide), "Wide", 945)]
    [InlineData(nameof(Strings.ReadingWidth_Full), "Full", double.PositiveInfinity)]
    [InlineData(nameof(Strings.ReadingWidth_Standard), "Standard", 750)]
    public void ChosenInSettings(string option, string width, double textWidth)
    {
        var chosen = Enum.Parse<ReadingWidth>(width);
        var appSession = NewAppSession();
        appSession.Settings.ReadingWidth = chosen == ReadingWidth.Full ? ReadingWidth.Wide : ReadingWidth.Full;
        var window = appSession.NewWindow();
        var document = window.Workbench.ActiveDocument;
        var editor = new SettingsEditor(appSession, []);
        var box = editor.Page(SettingsPage.General).GetLogicalDescendants().OfType<ComboBox>()
            .Single(b => b.ItemsSource is IEnumerable<string> items && items.Contains(Loc.T(option)));

        box.SelectedIndex = box.ItemsSource!.Cast<string>().ToList().IndexOf(Loc.T(option));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(chosen, appSession.Settings.ReadingWidth);
        Assert.Equal(chosen, new SettingsStore(Path.Combine(_temp.Path, "settings.json")).Load().ReadingWidth);
        Assert.Equal(textWidth, document.Editor.TextMaxWidth);
        Assert.Equal(textWidth, document.Reader.TextMaxWidth);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "At Full the column takes the pane whatever the font size")]
    public void FullAtAnyFontSize()
    {
        var appSession = NewAppSession();
        appSession.Settings.ReadingWidth = ReadingWidth.Full;
        var window = appSession.NewWindow();
        var document = window.Workbench.ActiveDocument;

        appSession.Settings.EditorFontSize = 22;
        appSession.OnSettingsChanged();

        Assert.Equal(double.PositiveInfinity, document.Editor.TextMaxWidth);
        Assert.Equal(double.PositiveInfinity, document.Reader.TextMaxWidth);
        window.Close();
    }

    [AvaloniaTheory(DisplayName = "Beside the editor, the preview's text is as wide as the reading width, or the pane less its padding at Full or in a narrow pane")]
    [InlineData("Standard", 2400)]
    [InlineData("Wide", 2400)]
    [InlineData("Full", 2400)]
    [InlineData("Wide", 1200)]
    public void PreviewBesideEditor(string width, double windowWidth)
    {
        var appSession = NewAppSession();
        appSession.Settings.SplitPreview = true;
        appSession.Settings.ReadingWidth = Enum.Parse<ReadingWidth>(width);
        var window = appSession.NewWindow();
        window.Width = windowWidth;
        window.Workbench.SetMode(DocumentMode.Edit);
        window.Workbench.ActiveDocument.Editor.Markdown = "# Hi\n\nOne line.\n";
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        var viewer = window.Workbench.ActiveDocument.Viewer;
        var pane = Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<ScrollViewer>(viewer)!;
        var room = pane.Bounds.Width - (2 * PreviewColumn.SidePadding);
        Assert.Equal(Math.Min(PreviewColumn.TextMaxWidth(appSession.Settings.ReadingWidth, appSession.Settings.EditorFontSize), room), viewer.Bounds.Width, 0.5);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The preview lays a document out with GitHub's proportions: a font size between blocks, its heading sizes and rules under the first two levels")]
    public void GitHubProportions()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        var viewer = window.Workbench.ActiveDocument.Viewer;

        Assert.Equal(1, viewer.BlockSpacing);
        Assert.Equal([2, 1.5, 1.25, 1, 0.875, 0.85], viewer.HeadingScale);
        Assert.True(viewer.ShowHeadingRules);
        window.Close();
    }

    private AppSession NewAppSession()
    {
        var appSession = new AppSession(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        appSession.Settings.Mode = DocumentMode.Edit;
        return appSession;
    }
}
