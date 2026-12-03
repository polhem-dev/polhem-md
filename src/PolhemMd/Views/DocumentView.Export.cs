using Avalonia.Platform.Storage;
using Polhem.Markdown;
using PolhemMd.Documents;
using PolhemMd.Export;
using PolhemMd.Localization;

namespace PolhemMd.Views;

/// <summary>Exporting the document in another format.</summary>
internal sealed partial class DocumentView
{
    /// <summary>Web pages, for the picker an exported page is saved with.</summary>
    internal static readonly FilePickerFileType HtmlFiles = new("HTML")
    {
        Patterns = ["*.html", "*.htm"],
        AppleUniformTypeIdentifiers = ["public.html"],
        MimeTypes = ["text/html"],
    };

    /// <summary>
    /// Asks where to save, and writes the document there as one HTML page with its images in it. The text is the
    /// editor's, unsaved changes included; the document itself does not change.
    /// </summary>
    public async Task ExportHtmlAsync()
    {
        var file = await _window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Loc.T(nameof(Strings.Picker_ExportHtml)),
            SuggestedFileName = HtmlExport.SuggestedFileName(_document.DisplayName),
            DefaultExtension = HtmlExport.Extension,
            FileTypeChoices = [HtmlFiles],
            ShowOverwritePrompt = true,
        });
        if (file?.TryGetLocalPath() is not { } path)
        {
            return;
        }
        try
        {
            string page;
            using (ShowGitHubProgress(Loc.T(nameof(Strings.Export_Writing))))
            {
                page = await WriteHtmlPageAsync(CancellationToken.None);
            }
            DocumentFile.Write(path, new DocumentText(page, HasByteOrderMark: false));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await MessageDialog.ShowAsync(_window, Loc.T(nameof(Strings.Dialog_CannotExportTitle)), ex.Message, Loc.T(nameof(Strings.Action_OK)));
        }
    }

    /// <summary>The HTML page of the document as the editor has it, with the settings the preview is drawn with.</summary>
    internal Task<string> WriteHtmlPageAsync(CancellationToken cancellationToken)
    {
        var settings = _workspace.Settings;
        return HtmlExport.WritePageAsync(
            _editor.Markdown ?? string.Empty,
            CreateExportOptions,
            ExportStyle.StyleSheet(settings.EditorFont, settings.EditorFontSize, settings.Theme, Loc.Culture),
            ImageFilter(),
            (source, token) => ExportImages.ReadAsync(source, _workspace.Http, token),
            cancellationToken);
    }

    /// <summary>
    /// The preview's options, less links to files on this computer: such a link names the user's folders, and leads
    /// nowhere once the page is opened elsewhere, so it is written as its text.
    /// </summary>
    private MarkdownOptions CreateExportOptions()
    {
        var options = CreateViewerOptions();
        options.AllowedLinkSchemes.Remove("file");
        return options;
    }
}
