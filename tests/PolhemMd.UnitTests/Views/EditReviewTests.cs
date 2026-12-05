using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Polhem.Markdown.Avalonia;
using PolhemMd.AI;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class EditReviewTests
{
    private const string Text = "Alpha one.\n\nBeta two.\n\nGamma three.\n";

    [AvaloniaFact(DisplayName = "Showing edits leaves the text as it was until one is accepted")]
    public void ShowDoesNotChangeText()
    {
        var (editor, review, _) = Create();

        review.Show(Plan(editor, ("one", "1"), ("two", "2")));

        Assert.Equal(Text, editor.Markdown);
        Assert.Equal(2, review.PendingCount);
        Assert.True(review.Bar.IsVisible);
    }

    [AvaloniaFact(DisplayName = "Accepting an edit replaces its text in one step that a single undo restores")]
    public void AcceptIsOneUndoStep()
    {
        var (editor, review, _) = Create();
        review.Show(Plan(editor, ("Beta two.", "Beta, rewritten at length.")));

        review.Accept(0);
        Assert.Equal("Alpha one.\n\nBeta, rewritten at length.\n\nGamma three.\n", editor.Markdown);
        Assert.Equal(0, review.PendingCount);
        Assert.False(review.Bar.IsVisible);

        Assert.True(editor.Undo());
        Assert.Equal(Text, editor.Markdown);
    }

    [AvaloniaFact(DisplayName = "Accept All applies every edit as one step to undo")]
    public void AcceptAllIsOneUndoStep()
    {
        var (editor, review, _) = Create();
        review.Show(Plan(editor, ("one", "1"), ("two", "2"), ("Gamma three.", "")));

        review.AcceptAll();
        Assert.Equal("Alpha 1.\n\nBeta 2.\n\n\n", editor.Markdown);

        Assert.True(editor.Undo());
        Assert.Equal(Text, editor.Markdown);
    }

    [AvaloniaFact(DisplayName = "Rejecting an edit leaves the text and keeps the others waiting")]
    public void Reject()
    {
        var (editor, review, _) = Create();
        review.Show(Plan(editor, ("one", "1"), ("two", "2")));

        review.Reject(0);

        Assert.Equal(Text, editor.Markdown);
        Assert.Equal("two", Assert.Single(review.Pending()).Original);
    }

    [AvaloniaFact(DisplayName = "An edit whose text the user changed afterwards is not applied")]
    public void ChangedTextIsNotApplied()
    {
        var (editor, review, _) = Create();
        review.Show(Plan(editor, ("Beta two.", "Beta 2."), ("one", "1")));
        var beta = Text.IndexOf("two", StringComparison.Ordinal);

        editor.Replace(beta, 3, "TWO");
        review.AcceptAll();

        Assert.Equal("Alpha 1.\n\nBeta TWO.\n\nGamma three.\n", editor.Markdown);
    }

    [AvaloniaFact(DisplayName = "Edits move with text typed before them")]
    public void EditsFollowTyping()
    {
        var (editor, review, _) = Create();
        review.Show(Plan(editor, ("Gamma", "Delta")));

        editor.Replace(0, 0, "Intro.\n\n");
        review.Accept(0);

        Assert.Equal("Intro.\n\nAlpha one.\n\nBeta two.\n\nDelta three.\n", editor.Markdown);
    }

    [AvaloniaFact(DisplayName = "Previous and next go from change to change, round at the ends")]
    public void StepsThroughChanges()
    {
        var (editor, review, _) = Create();
        review.Show(Plan(editor, ("one", "1"), ("two", "2"), ("three", "3")));
        Assert.Equal(0, review.CurrentChange);

        review.ShowChange(1);
        Assert.Equal(1, review.CurrentChange);
        review.ShowChange(-1);
        review.ShowChange(-1);
        Assert.Equal(2, review.CurrentChange);

        review.Reject(2);
        Assert.Equal(1, review.CurrentChange);
    }

    [AvaloniaFact(DisplayName = "The review's buttons are icons named for screen readers")]
    public void ButtonsAreNamed()
    {
        var (editor, review, window) = Create();
        review.Show(Plan(editor, ("one", "1")));
        Dispatcher.UIThread.RunJobs();

        var names = window.GetVisualDescendants().OfType<PolhemMd.Theme.IconButton>()
            .Select(b => Avalonia.Automation.AutomationProperties.GetName(b)).ToList();
        Assert.Contains("Accept All", names);
        Assert.Contains("Reject All", names);
        Assert.Contains("Next Change", names);
        Assert.Contains("Accept", names);
        Assert.Contains("Reject", names);
    }

    [AvaloniaFact(DisplayName = "A change already in view leaves the editor where it is, and one out of view is scrolled to")]
    public void ScrollsOnlyWhenOutOfView()
    {
        var (editor, review, _) = Create();
        editor.Markdown = string.Concat(Enumerable.Range(1, 200).Select(i => $"Line {i}.\n\n"));
        Dispatcher.UIThread.RunJobs();

        review.Show(Plan(editor, ("Line 2.", "Second line.")));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(0, editor.FirstVisibleSourceOffset);

        review.RejectAll();
        review.Show(Plan(editor, ("Line 150.", "Far line.")));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(editor.Markdown!.IndexOf("Line 150.", StringComparison.Ordinal), editor.FirstVisibleSourceOffset);
    }

    private static EditPlan Plan(MarkdownEditor editor, params (string Original, string Replacement)[] edits) =>
        EditLocator.Locate(editor.Markdown!, [.. edits.Select(e => new ProposedEdit { Original = e.Original, Replacement = e.Replacement })]);

    private static (MarkdownEditor Editor, EditReview Review, Window Window) Create()
    {
        var editor = new MarkdownEditor { Markdown = Text };
        var overlay = new Canvas();
        var review = new EditReview(editor, overlay);
        var window = new Window { Width = 800, Height = 600, Content = new DockPanel { Children = { review.Bar, new Panel { Children = { editor, overlay } } } } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (editor, review, window);
    }
}
