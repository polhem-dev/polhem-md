using Avalonia.Controls;

namespace PolhemMd.Views;

/// <summary>
/// The single-view UI's page for one document, with its name at the top: a <see cref="DocumentView"/> that reads it, in
/// the reader with the table of contents on the rail along its edge.
/// </summary>
internal sealed class DocumentPage : ContentPage
{
    private readonly TextBlock _title;

    public DocumentPage(MainView main, AppSessionBase appSession, string name)
    {
        _title = MainView.PageTitle(name);
        Header = _title;
        View = new DocumentView(appSession, main);
        View.ApplyMode(main.Mode);
        Content = View;
    }

    /// <summary>Whether a GitHub file is on its repository's default branch, which the recent list then leaves out.</summary>
    internal bool OnDefaultBranch { get; init; }

    /// <summary>What reads the document.</summary>
    internal DocumentView View { get; }

    protected override Type StyleKeyOverride => typeof(ContentPage);

    /// <summary>Shows the document's name, once it is read, in the top bar.</summary>
    internal void ShowName()
    {
        if (!View.IsBlank)
        {
            _title.Text = View.Document.DisplayName;
        }
    }

    /// <summary>Lets the document go once the page is left, rather than covered by another.</summary>
    protected override void OnNavigatedFrom(NavigatedFromEventArgs args)
    {
        base.OnNavigatedFrom(args);
        if (args.NavigationType != NavigationType.Push)
        {
            View.Dispose();
        }
    }
}
