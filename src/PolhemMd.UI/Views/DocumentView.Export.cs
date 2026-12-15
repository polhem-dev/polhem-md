using System.Globalization;
using Avalonia.Platform.Storage;
using Polhem.Markdown;
using Polhem.Markdown.Avalonia;
using PolhemMd.Documents;
using PolhemMd.Export;
using PolhemMd.Localization;
using PolhemMd.Theme;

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

    /// <summary>PDF files, for the picker an exported PDF is saved with.</summary>
    internal static readonly FilePickerFileType PdfFiles = new("PDF")
    {
        Patterns = ["*.pdf"],
        AppleUniformTypeIdentifiers = ["com.adobe.pdf"],
        MimeTypes = ["application/pdf"],
    };

    /// <summary>The extension of an exported PDF.</summary>
    private const string PdfExtension = "pdf";

    /// <summary>
    /// Asks where to save, and writes the document there as one HTML page with its images in it. The text is the
    /// editor's, unsaved changes included; the document itself does not change.
    /// </summary>
    public async Task ExportHtmlAsync()
    {
        await ExportAsync(nameof(Strings.Picker_ExportHtml), HtmlExport.Extension, HtmlFiles, async () =>
            DocumentFile.Encode(new DocumentText(await WriteHtmlPageAsync(CancellationToken.None), HasByteOrderMark: false)));
    }

    /// <summary>
    /// Asks where to save, and writes the document there as a PDF that looks as Read does, on light paper. The text is
    /// the editor's, unsaved changes included; the document itself does not change.
    /// </summary>
    public Task ExportPdfAsync() =>
        ExportAsync(nameof(Strings.Picker_ExportPdf), PdfExtension, PdfFiles, () => WritePdfAsync(CancellationToken.None));

    /// <summary>Asks where to save, and writes what <paramref name="write"/> makes there, telling the user if it fails.</summary>
    private async Task ExportAsync(string title, string extension, FilePickerFileType type, Func<Task<byte[]>> write)
    {
        var file = await _window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Loc.T(title),
            SuggestedFileName = ExportFile.SuggestedName(_document.Title, _document.DisplayName, extension),
            DefaultExtension = extension,
            FileTypeChoices = [type],
            ShowOverwritePrompt = true,
        });
        if (file is not null)
        {
            await ExportToAsync(file, await _appSession.PathOfPickedAsync(file), write);
        }
    }

    /// <summary>
    /// Writes what <paramref name="write"/> makes to the picked <paramref name="file"/>, by its <paramref name="path"/>
    /// where it has one, telling the user if it fails.
    /// </summary>
    internal async Task ExportToAsync(IStorageFile file, string? path, Func<Task<byte[]>> write)
    {
        try
        {
            byte[] bytes;
            using (ShowGitHubProgress(Loc.T(nameof(Strings.Export_Writing))))
            {
                bytes = await write();
            }
            if (path is not null)
            {
                DocumentFile.Write(path, bytes);
            }
            else
            {
                // A file handed over without a path, as Android's picker and the browser's do, is written through the
                // picker's item; a browser that cannot write a picked file downloads it.
                await (await StorageItemFile.CreateAsync(file, _appSession.PickedFilesWritable)).WriteAsync(bytes);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await _window.ShowMessageAsync( Loc.T(nameof(Strings.Dialog_CannotExportTitle)), ex.Message, Loc.T(nameof(Strings.Action_OK)));
        }
    }

    /// <summary>The HTML page of the document as the editor has it, with the settings the preview is drawn with.</summary>
    internal Task<string> WriteHtmlPageAsync(CancellationToken cancellationToken)
    {
        var settings = _appSession.Settings;
        return HtmlExport.WritePageAsync(
            _editor.Markdown ?? string.Empty,
            CreateExportOptions,
            ExportStyle.StyleSheet(settings.EditorFont, settings.EditorFontSize, settings.ReadingWidth, settings.Theme, Loc.Culture),
            ImageFilter(),
            ReadImageAsync,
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

    /// <summary>
    /// The PDF of the document as the editor has it, with the preview's font and images, in light colors on paper of the
    /// user's region.
    /// </summary>
    /// <remarks>
    /// <see cref="MarkdownPdf"/> lays the document out in a viewer of its own, out of sight, so the preview the user
    /// sees does not change. It loads the images the preview would, and no others. Its viewer keeps the package's
    /// default layout, not <see cref="PreviewLayout"/>, because <see cref="MarkdownPdfOptions"/> has no block spacing,
    /// heading scale or heading rules to set.
    /// </remarks>
    internal async Task<byte[]> WritePdfAsync(CancellationToken cancellationToken)
    {
        var settings = _appSession.Settings;
        var allowsImage = ImageFilter();
        var options = new MarkdownPdfOptions
        {
            Paper = PdfPaper.For(RegionInfo.CurrentRegion),
            // The package titles the PDF with its first heading, and does not take the front matter's title, which is not
            // one of the headings. A document with neither is named as its tab is.
            Title = _document.Title ?? (_viewer.Headings.Count > 0 ? null : _document.DisplayName),
            FontFamily = AppFonts.Document(settings.EditorFont, Loc.Culture),
            FontSize = settings.EditorFontSize,
            CodeFontFamily = AppFonts.Code,
            CjkFontFamily = AppFonts.Cjk(Loc.Culture),
            MarkdownOptions = CreateViewerOptions(),
            ImageLoader = async (source, token) =>
                allowsImage(source) && await ReadImageAsync(source, token) is { } image
                    ? new MemoryStream(image.Data.ToArray(), writable: false)
                    : null,
        };
        using var output = new MemoryStream();
        await MarkdownPdf.WriteAsync(_editor.Markdown ?? string.Empty, output, options, cancellationToken);
        return output.ToArray();
    }
}
