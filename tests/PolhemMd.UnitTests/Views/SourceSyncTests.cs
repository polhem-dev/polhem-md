using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Polhem.Markdown.Avalonia;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class SourceSyncTests
{
    private static readonly string Text = string.Concat(Enumerable.Range(1, 80).Select(i => $"Line {i} of the document.\n\n"));

    [AvaloniaFact(DisplayName = "New text in the preview leaves the editor where it is, as the preview's position then stands for the old text")]
    public void NewPreviewTextLeavesEditor()
    {
        var editor = new MarkdownEditor { Markdown = Text };
        var viewer = new MarkdownViewer { Markdown = "# Notes\n\nShort.\n" };
        var scroll = new ScrollViewer { Content = viewer };
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition() } };
        Grid.SetColumn(scroll, 1);
        grid.Children.Add(editor);
        grid.Children.Add(scroll);
        _ = new SourceSync(editor, viewer, scroll);
        var window = new Window { Width = 800, Height = 300, Content = grid };
        window.Show();
        Settle(window);
        var line = Text.IndexOf("Line 30 of", StringComparison.Ordinal);
        editor.ScrollToSourceOffset(line);
        Settle(window);
        Assert.Equal(line, editor.FirstVisibleSourceOffset);

        // The preview catches up with the editor's text, as it does a moment after typing stops.
        viewer.Markdown = Text;
        Settle(window);

        Assert.Equal(line, editor.FirstVisibleSourceOffset);
        window.Close();
    }

    private static void Settle(Window window)
    {
        for (var i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
