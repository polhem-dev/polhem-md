using Avalonia.Controls;

namespace PolhemMd.Views;

/// <summary>
/// What a dialog shows and the answer it gives, apart from where it shows: a window of its own on the desktop, a card
/// over the page in the single-view UI. The content ends the dialog with <see cref="Close"/>; the host ends it with
/// <see cref="Cancel"/> when the user presses Escape or closes its window.
/// </summary>
/// <typeparam name="TResult">The answer.</typeparam>
internal sealed class DialogForm<TResult>
{
    private readonly TaskCompletionSource<TResult> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TResult _cancelled;

    /// <param name="title">The title, which a window also shows in its title bar.</param>
    /// <param name="width">The widest the dialog grows.</param>
    /// <param name="cancelled">The answer when the dialog is cancelled.</param>
    public DialogForm(string title, double width, TResult cancelled)
    {
        Title = title;
        Width = width;
        _cancelled = cancelled;
    }

    /// <summary>The title, which a window also shows in its title bar.</summary>
    public string Title { get; }

    /// <summary>The widest the dialog grows.</summary>
    public double Width { get; }

    /// <summary>What the dialog shows, its title line and buttons included.</summary>
    public Control Content { get; set; } = new Panel();

    /// <summary>The box to type in first, which takes the focus with its text selected when the dialog shows.</summary>
    public TextBox? Input { get; set; }

    /// <summary>Whether a window shows the app's icon beside the content, as a message does.</summary>
    public bool ShowsIcon { get; init; }

    /// <summary>The answer, once the dialog ends.</summary>
    public Task<TResult> Answer => _answer.Task;

    /// <summary>Ends the dialog with <paramref name="answer"/>, unless it ended already.</summary>
    public void Close(TResult answer) => _answer.TrySetResult(answer);

    /// <summary>Ends the dialog with the answer for cancelling, unless it ended already.</summary>
    public void Cancel() => Close(_cancelled);
}
