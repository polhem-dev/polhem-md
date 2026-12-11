namespace PolhemMd.Views;

/// <summary>The questions the documents in the window ask, as dialogs over it.</summary>
internal sealed partial class DocumentWindow
{
    /// <inheritdoc/>
    public Task<TResult> ShowAsync<TResult>(DialogForm<TResult> form) => DialogWindow.ShowAsync(this, form);
}
