using System.Globalization;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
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

    /// <summary>How long a PDF waits at most for the document's images to load and be laid out.</summary>
    private static readonly TimeSpan s_pdfLayoutTimeout = TimeSpan.FromSeconds(30);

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
        ExportAsync(nameof(Strings.Picker_ExportPdf), PdfExport.Extension, PdfFiles, () => WritePdfAsync(CancellationToken.None));

    /// <summary>Asks where to save, and writes what <paramref name="write"/> makes there, telling the user if it fails.</summary>
    private async Task ExportAsync(string title, string extension, FilePickerFileType type, Func<Task<byte[]>> write)
    {
        var file = await _window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Loc.T(title),
            SuggestedFileName = ExportFile.SuggestedName(_document.DisplayName, extension),
            DefaultExtension = extension,
            FileTypeChoices = [type],
            ShowOverwritePrompt = true,
        });
        if (file?.TryGetLocalPath() is not { } path)
        {
            return;
        }
        try
        {
            byte[] bytes;
            using (ShowGitHubProgress(Loc.T(nameof(Strings.Export_Writing))))
            {
                bytes = await write();
            }
            DocumentFile.Write(path, bytes);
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

    /// <summary>
    /// The PDF of the document as the editor has it, drawn as the preview is with the preview's font and images, in
    /// light colors on paper of the user's region.
    /// </summary>
    /// <remarks>
    /// A viewer of its own lays the document out at the page's width, out of sight in this view, so the preview the
    /// user sees does not change. It loads the images the preview would, and no others.
    /// </remarks>
    internal async Task<byte[]> WritePdfAsync(CancellationToken cancellationToken)
    {
        var settings = _workspace.Settings;
        var paper = PdfPaper.For(RegionInfo.CurrentRegion);
        var loading = 0;
        var viewer = new MarkdownViewer
        {
            CjkFontFamily = AppFonts.Cjk(Loc.Culture),
            CodeFontFamily = AppFonts.Code,
            Width = PdfExport.ColumnWidth(paper),
            Options = CreateViewerOptions(),
            ImageRequestFilter = ImageFilter(),
            ImageLoader = async (source, token) =>
            {
                Interlocked.Increment(ref loading);
                try
                {
                    return await ExportImages.ReadAsync(source, _workspace.Http, token) is { } image
                        ? new MemoryStream(image.Data.ToArray(), writable: false)
                        : null;
                }
                finally
                {
                    Interlocked.Decrement(ref loading);
                }
            },
        };
        TextElement.SetFontFamily(viewer, AppFonts.Document(settings.EditorFont, Loc.Culture));
        TextElement.SetFontSize(viewer, settings.EditorFontSize);
        var paperColors = new ThemeVariantScope { RequestedThemeVariant = ThemeVariant.Light, Child = viewer };
        // The text color is inherited from the window, in the window's theme, so it is looked up again in the light one.
        AppTheme.Bind(paperColors, TextElement.ForegroundProperty, "SystemControlForegroundBaseHighBrush");
        // NOTE: the viewer has to be in the window to be styled and laid out. A canvas of no size keeps it out of sight.
        var host = new Canvas { Width = 0, Height = 0, ClipToBounds = true, IsHitTestVisible = false, Children = { paperColors } };
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        _root.Children.Add(host);
        try
        {
            viewer.Markdown = _editor.Markdown ?? string.Empty;
            await SettleAsync(viewer, () => Volatile.Read(ref loading), cancellationToken);
            var title = viewer.Headings.Count > 0 ? viewer.Headings[0].Text : _document.DisplayName;
            return await PdfExport.WriteAsync(viewer, paper, title, settings.EditorFontSize);
        }
        finally
        {
            _root.Children.Remove(host);
            // Following a link inside the document, as finding the links does, moves the focus to its heading.
            (focused as InputElement)?.Focus();
        }
    }

    /// <summary>
    /// Waits until the viewer has loaded its images and its height has stopped changing, or until
    /// <see cref="s_pdfLayoutTimeout"/> has passed.
    /// </summary>
    private static async Task SettleAsync(MarkdownViewer viewer, Func<int> loading, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + s_pdfLayoutTimeout;
        var height = -1.0;
        var steady = 0;
        while (steady < 4 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(50, cancellationToken);
            viewer.UpdateLayout();
            if (loading() == 0 && Math.Abs(viewer.Bounds.Height - height) < 0.5)
            {
                steady++;
            }
            else
            {
                steady = 0;
            }
            height = viewer.Bounds.Height;
        }
    }
}
