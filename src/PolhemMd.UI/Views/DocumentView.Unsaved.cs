using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Documents;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The text of a document that nothing writes or keeps, kept as it is typed where the session keeps such texts, and the
/// bar a document shows once that text came back in a later run (polhem-dev/polhem-md#304).
/// </summary>
internal sealed partial class DocumentView
{
    private Border _restoredBar = null!;

    // The ID the document's text is kept under, once it was kept or came back.
    private string? _unsavedId;
    private bool _restored;

    /// <summary>Whether the bar that says the text came back shows; for tests.</summary>
    internal bool ShowsRestoredBar => _restoredBar.IsVisible;

    /// <summary>
    /// Whether the session keeps the document's text for the next run: a new document, or a picked file, as the page
    /// loses its access to the file when it is reloaded. A file on disk, a GitHub or Drive file and a web page are not.
    /// </summary>
    private bool KeepsUnsavedText =>
        _appSession.KeepsUnsavedTexts && _document.Path is null && _document.GitHub is null && _document.Drive is null && _document.Address is null;

    /// <summary>
    /// Opens the kept text again: in a new document, or in the file it was read from, which reads as it was and is
    /// saved to a new file. The bar says the text came back.
    /// </summary>
    internal async Task RestoreUnsavedAsync(UnsavedText kept)
    {
        var document = kept.Name is { } name
            ? await MarkdownDocument.LoadStoredAsync(new KeptStoredFile(name, kept.Saved))
            : MarkdownDocument.CreateUntitled();
        document.Text = kept.Text;
        SetDocument(document);
        _unsavedId = kept.Id;
        _restored = true;
        ShowState();
    }

    /// <summary>Keeps the document's text while it has changes, or drops what was kept once it has none.</summary>
    private void KeepUnsavedText()
    {
        if (!KeepsUnsavedText || !_document.IsDirty)
        {
            ForgetUnsavedTextIfDone();
            return;
        }
        _unsavedId ??= Guid.NewGuid().ToString("N");
        try
        {
            _appSession.UnsavedDocuments.Save(new UnsavedText
            {
                Id = _unsavedId,
                Name = _document.Stored?.Name,
                Saved = _document.Saved.Text,
                Text = _document.Text,
                Kept = DateTimeOffset.UtcNow,
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The text stays in the tab; it is kept again with the next change.
        }
    }

    /// <summary>Drops the kept text once the document has no changes nothing keeps: saved, undone or put in a file.</summary>
    private void ForgetUnsavedTextIfDone()
    {
        if (_unsavedId is not null && !(KeepsUnsavedText && _document.IsDirty))
        {
            ForgetUnsavedText();
        }
    }

    /// <summary>
    /// Drops the kept text as the tab or page closes, which it does once the changes were saved or the user chose not to
    /// keep them. Letting the view go as the app quits keeps the text.
    /// </summary>
    internal void OnClosing() => ForgetUnsavedText();

    private void ForgetUnsavedText()
    {
        if (_unsavedId is not { } id)
        {
            return;
        }
        _unsavedId = null;
        _restored = false;
        try
        {
            _appSession.UnsavedDocuments.Delete(id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // What stays behind comes back in the next run, where the user can discard it.
        }
    }

    /// <summary>
    /// Throws the restored changes away, as the bar's Discard does: a file goes back to its text, and a new document's tab
    /// closes.
    /// </summary>
    internal async Task DiscardRestoredAsync()
    {
        _loadingText = true;
        _editor.Markdown = _document.Saved.Text;
        _loadingText = false;
        _document.Text = _document.Saved.Text;
        _viewer.Markdown = _document.Text;
        ForgetUnsavedText();
        ShowState();
        UpdateWelcome();
        if (_document.Stored is null)
        {
            await _window.CloseDocumentAsync(this);
        }
    }

    private Border CreateRestoredBar()
    {
        var text = LocBindings.Bind(new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center }, TextBlock.TextProperty, nameof(Strings.Document_RestoredUnsaved));
        var save = LocBindings.Bind(new Button { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(AppTheme.Space2, 0, 0, 0) }, ContentControl.ContentProperty, nameof(Strings.Action_Save));
        save.Click += (_, _) => _ = SaveAsync();
        var discard = LocBindings.Bind(new Button { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(AppTheme.Space2, 0, 0, 0) }, ContentControl.ContentProperty, nameof(Strings.Action_Discard));
        discard.Click += (_, _) => _ = DiscardRestoredAsync();
        var icon = new IconGlyph(AppIcons.RotateCcw, 16) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, AppTheme.Space2, 0) };
        TextElement.SetForeground(icon, AppTheme.AccentForeground);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Children = { save, discard } };
        DockPanel.SetDock(icon, Dock.Left);
        DockPanel.SetDock(buttons, Dock.Right);
        _restoredBar = AppTheme.Bind(
            new Border
            {
                IsVisible = false,
                Padding = new Thickness(AppTheme.Space3, AppTheme.Space2),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = new DockPanel { Children = { icon, buttons, text } },
            },
            Border.BackgroundProperty,
            AppTheme.PanelBackground);
        AppTheme.Bind(_restoredBar, Border.BorderBrushProperty, AppTheme.Divider);
        return _restoredBar;
    }

    /// <summary>Shows the bar while the changes that came back are neither saved nor thrown away.</summary>
    private void UpdateRestoredBar()
    {
        ForgetUnsavedTextIfDone();
        _restoredBar.IsVisible = _restored && _document.IsDirty;
    }
}
