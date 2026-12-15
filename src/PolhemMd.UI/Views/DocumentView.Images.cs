using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Polhem.Markdown;
using PolhemMd.Documents;
using PolhemMd.Export;
using PolhemMd.GitHub;
using PolhemMd.GoogleDrive;
using PolhemMd.Localization;

namespace PolhemMd.Views;

/// <summary>
/// Images pasted or dropped into the editor. Each goes to the images folder beside the document, and a link to it goes
/// where the caret is: a file document's image is written at once, a Google Drive file's uploaded at once, and a GitHub
/// file's waits, shown in the preview, to be submitted with the text.
/// </summary>
internal sealed partial class DocumentView
{
    // Whether the preview's images are loaded here, as a GitHub file's are.
    private bool _loadsPreviewImages;

    /// <summary>The time an image without a name is named by; tests set it.</summary>
    internal Func<DateTime> ImageTime { get; set; } = () => DateTime.Now;

    /// <summary>Whether images may be added to the document now: not to one read from the web, nor while it is being submitted.</summary>
    private bool CanAddImages => !_document.IsReadOnly && !_editor.IsReadOnly;

    /// <summary>Takes image files dropped on the editor, and, where the editor takes its own paste key, images pasted.</summary>
    private void AcceptImages()
    {
        // The text area inside the editor allows drops for its own drags of text; this lets the rest of the editor, such
        // as its formatting bar, take images too.
        DragDrop.SetAllowDrop(_editor, true);
        // IMPORTANT: drag and drop events only bubble, so a tunnel handler is never called and the pointer shows nothing
        // can be dropped. They are taken even when handled, as the text area handles the drags of text.
        _editor.AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            if (CanAddImages && DroppedImages(e.DataTransfer).Count > 0)
            {
                e.DragEffects = DragDropEffects.Copy;
                e.Handled = true;
            }
        }, RoutingStrategies.Bubble, handledEventsToo: true);
        _editor.AddHandler(DragDrop.DropEvent, async (_, e) =>
        {
            if (CanAddImages && DroppedImages(e.DataTransfer) is { Count: > 0 } paths)
            {
                e.Handled = true;
                await AddImageFilesAsync(paths);
            }
        }, RoutingStrategies.Bubble, handledEventsToo: true);
        // NOTE: on macOS the Edit menu takes the paste key and calls PasteAsync. Elsewhere the editor pastes on its own,
        // with its own handling of an address pasted over a selection, so the key is left to it, and an image is added
        // after it when the clipboard holds no text that the editor pasted.
        if (!OperatingSystem.IsMacOS())
        {
            _editor.AddHandler(KeyDownEvent, (_, e) =>
            {
                if (IsPasteKey(e) && CanAddImages)
                {
                    Dispatcher.UIThread.Post(() => _ = PasteImagesAsync(filesBeforeText: false));
                }
            }, RoutingStrategies.Tunnel, handledEventsToo: true);
        }
    }

    private static bool IsPasteKey(KeyEventArgs e) =>
        (e.Key == Key.V && e.KeyModifiers == KeyModifiers.Control) || (e.Key == Key.Insert && e.KeyModifiers == KeyModifiers.Shift);

    /// <summary>
    /// Pastes into the editor, as the Edit menu does: image files on the clipboard, or else its text, or else an image
    /// such as a screenshot.
    /// </summary>
    internal async Task PasteAsync()
    {
        if (!await PasteImagesAsync(filesBeforeText: true))
        {
            await _editor.PasteAsync();
        }
    }

    /// <summary>Adds the images on the clipboard, and returns whether there were any.</summary>
    /// <param name="filesBeforeText">
    /// Whether image files count before text. A file manager puts a file's name on the clipboard as text with the file,
    /// so the files come first, unless the editor has pasted the text already.
    /// </param>
    private async Task<bool> PasteImagesAsync(bool filesBeforeText)
    {
        if (!CanAddImages || TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
        {
            return false;
        }
        var formats = await clipboard.GetDataFormatsAsync();
        var hasText = formats.Contains(DataFormat.Text);
        if ((filesBeforeText || !hasText)
            && await clipboard.TryGetFilesAsync() is { } items
            && items.Select(i => i.TryGetLocalPath()).OfType<string>().Where(ImageNames.IsImageFile).ToList() is { Count: > 0 } paths)
        {
            await AddImageFilesAsync(paths);
            return true;
        }
        if (hasText || !formats.Contains(DataFormat.Bitmap))
        {
            return false;
        }
        using var bitmap = await clipboard.TryGetBitmapAsync();
        if (bitmap is null)
        {
            return false;
        }
        using var png = new MemoryStream();
        bitmap.Save(png, Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        await AddImagesAsync([(null, png.ToArray())]);
        return true;
    }

    private static List<string> DroppedImages(IDataTransfer data) =>
        [.. (data.TryGetFiles() ?? []).Select(f => f.TryGetLocalPath()).OfType<string>().Where(ImageNames.IsImageFile)];

    private async Task AddImageFilesAsync(IReadOnlyList<string> paths)
    {
        var images = new List<(string? Name, byte[] Data)>();
        foreach (var path in paths)
        {
            try
            {
                images.Add((Path.GetFileName(path), await File.ReadAllBytesAsync(path)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                await _window.ShowMessageAsync( Loc.T(nameof(Strings.Image_AddFailed)), Loc.F(nameof(Strings.Image_ReadFailed), Path.GetFileName(path), ex.Message), Loc.T(nameof(Strings.Action_OK)));
                return;
            }
        }
        await AddImagesAsync(images);
    }

    /// <summary>
    /// Adds images to the document and links to them where the caret is, as one step to undo. A large image is asked
    /// about first, and a document never saved is saved first, as its images go beside it.
    /// </summary>
    /// <param name="images">Each image's own file name, or <see langword="null"/> for one without, and its bytes.</param>
    internal async Task AddImagesAsync(IReadOnlyList<(string? Name, byte[] Data)> images)
    {
        if (!CanAddImages || images.Count == 0)
        {
            return;
        }
        if (!await ConfirmLargeImagesAsync(images))
        {
            return;
        }
        List<string>? names;
        if (_document.GitHub is { } original)
        {
            names = await StageGitHubImagesAsync(original, images);
        }
        else if (_document.Drive is { } drive)
        {
            names = await UploadDriveImagesAsync(drive.File, images);
        }
        else
        {
            names = await WriteImagesAsync(images);
        }
        if (names is not { Count: > 0 })
        {
            return;
        }
        var markdown = string.Join("\n", names.Select(ImageNames.Markdown));
        var start = _editor.SelectionStart;
        _editor.Replace(start, _editor.SelectionLength, markdown);
        _editor.Select(start + markdown.Length, 0);
        FocusEditor();
    }

    private async Task<bool> ConfirmLargeImagesAsync(IReadOnlyList<(string? Name, byte[] Data)> images)
    {
        if (images.FirstOrDefault(i => i.Data.Length > ImageNames.LargeBytes) is not { Data: not null } large)
        {
            return true;
        }
        var megabytes = (large.Data.Length / (1024.0 * 1024.0)).ToString("0.#", CultureInfo.CurrentCulture);
        var name = large.Name ?? Loc.T(nameof(Strings.Image_Unnamed));
        return await _window.ShowMessageAsync(
            Loc.T(nameof(Strings.Image_LargeTitle)),
            Loc.F(nameof(Strings.Image_LargeMessage), name, megabytes),
            Loc.T(nameof(Strings.Image_AddAnyway)),
            Loc.T(nameof(Strings.Action_Cancel))) == 0;
    }

    /// <summary>
    /// Writes the images to the images folder beside the document's file, each by a name no file there has, and returns
    /// their names; <see langword="null"/> when the document was not saved, its folder was not allowed, or a write failed.
    /// </summary>
    private async Task<List<string>?> WriteImagesAsync(IReadOnlyList<(string? Name, byte[] Data)> images)
    {
        if (_document.Path is null && !await SaveAsAsync())
        {
            return null;
        }
        var documentFolder = Path.GetDirectoryName(_document.Path!)!;
        if (!_appSession.FolderAccess.CanRead(documentFolder) && !await AllowFolderAsync(documentFolder))
        {
            return null;
        }
        var folder = Path.Combine(documentFolder, ImageNames.Folder);
        var names = new List<string>();
        try
        {
            Directory.CreateDirectory(folder);
            foreach (var (original, data) in images)
            {
                var name = ImageNames.Choose(original, ImageTime(), n => File.Exists(Path.Combine(folder, n)));
                // A new file only: an image is never written over a file of the same name.
                await using (var file = new FileStream(Path.Combine(folder, name), FileMode.CreateNew, FileAccess.Write))
                {
                    await file.WriteAsync(data);
                }
                names.Add(name);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await _window.ShowMessageAsync( Loc.T(nameof(Strings.Image_AddFailed)), Loc.F(nameof(Strings.Image_WriteFailed), folder, ex.Message), Loc.T(nameof(Strings.Action_OK)));
            return null;
        }
        return names;
    }

    /// <summary>
    /// Keeps the images to submit with the GitHub file, each by a name that neither another waiting image nor a file in
    /// the repository's images folder has, and returns their names; <see langword="null"/> when GitHub could not be asked.
    /// </summary>
    private async Task<List<string>?> StageGitHubImagesAsync(GitHubFileContent original, IReadOnlyList<(string? Name, byte[] Data)> images)
    {
        // A checkout on macOS or Windows cannot hold two names that differ only in case, so neither may the images.
        var taken = new HashSet<string>(_document.PendingImages.Select(i => i.Name), StringComparer.OrdinalIgnoreCase);
        var staged = new List<PastedImage>();
        try
        {
            using (ShowGitHubProgress(Loc.T(nameof(Strings.Image_Checking))))
            {
                foreach (var (own, data) in images)
                {
                    var name = ImageNames.Choose(own, ImageTime(), taken.Contains);
                    while (await _appSession.GitHubClient.FileShaAsync(original.File with { Path = original.File.Beside(ImageNames.RelativePath(name)) }, original.HeadOid, CancellationToken.None) is not null)
                    {
                        taken.Add(name);
                        name = ImageNames.Choose(own, ImageTime(), taken.Contains);
                    }
                    taken.Add(name);
                    staged.Add(new PastedImage(name, data));
                }
            }
        }
        catch (GitHubException ex)
        {
            await ShowGitHubFailureAsync(ex, original.File, nameof(Strings.Image_AddFailed));
            return null;
        }
        foreach (var image in staged)
        {
            _document.AddPendingImage(image);
            try
            {
                _appSession.GitHubDrafts.SaveImage(original.File, image);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The image still waits here and goes with the text; only a restart before then loses it.
                _error = Loc.F(nameof(Strings.GitHub_DraftFailed), ex.Message);
                ShowState();
            }
        }
        // The preview finds the waiting images from now on, before the text that links to them is in it.
        UpdateViewerBase();
        return [.. staged.Select(i => i.Name)];
    }

    /// <summary>
    /// Has the preview load a GitHub file's images here: those waiting to be submitted, which the repository does not have
    /// yet, and those in a private repository, as the signed-in user; a Google Drive file's, from Drive; and every
    /// document's where images are read as a web page reads them, as a workflow badge is read from another address
    /// there. Any other document's are given back to the viewer.
    /// </summary>
    private void UpdatePreviewImageLoader()
    {
        if (_document.GitHub is not null || _document.Drive is not null || _appSession.ReadsImagesAsWebPage)
        {
            var read = ImageReader();
            _viewer.ImageLoader = async (source, token) =>
                await read(source, token) is { } image ? new MemoryStream(image.Data.ToArray(), writable: false) : null;
            _loadsPreviewImages = true;
        }
        else if (_loadsPreviewImages)
        {
            _viewer.ImageLoader = null;
            _loadsPreviewImages = false;
        }
    }

    /// <summary>Reads an image the document shows, for an export.</summary>
    private Task<MarkdownImageContent?> ReadImageAsync(Uri source, CancellationToken cancellationToken) =>
        ImageReader()(source, cancellationToken);

    /// <summary>
    /// Makes a reader of the images the document shows. For a GitHub file it reads one waiting to be submitted from
    /// here, then one in the file's own repository as the signed-in user, and any other as the web serves it; for a
    /// Google Drive file one beside it from Drive; for any other document, as its folder or the web serves it. Where
    /// images are read as a web page reads them, a GitHub workflow badge is read from the address
    /// <see cref="WorkflowBadge"/> gives.
    /// </summary>
    /// <remarks>The preview's loader runs on a background thread, so the reader holds the file, the images and the rules as they are now.</remarks>
    private Func<Uri, CancellationToken, Task<MarkdownImageContent?>> ImageReader()
    {
        var read = SourceReader();
        return _appSession.ReadsImagesAsWebPage ? (source, token) => read(RequestedAddress(source), token) : read;
    }

    /// <summary>The address an image is asked for at: its own, or where a workflow badge is read from instead.</summary>
    private Uri RequestedAddress(Uri image) =>
        _appSession.ReadsImagesAsWebPage && WorkflowBadge.ReadableAddress(image) is { } badge ? badge : image;

    private Func<Uri, CancellationToken, Task<MarkdownImageContent?>> SourceReader()
    {
        var http = _appSession.Http;
        if (_document.Drive is { } driveContent)
        {
            var drive = driveContent.File.Parent is { } folder ? new DriveImageReader(_appSession.DriveClient, folder) : null;
            return (source, token) => DriveImageReader.IsDriveAddress(source)
                ? drive?.ReadAsync(source, token) ?? Task.FromResult<MarkdownImageContent?>(null)
                : ExportImages.ReadAsync(source, http, token);
        }
        if (_document.GitHub is not { } content)
        {
            return (source, token) => ExportImages.ReadAsync(source, http, token);
        }
        var file = content.File;
        var pending = _document.PendingImages.ToList();
        var reader = _appSession.GitHubImages;
        var filter = ImageFilter();
        return (source, token) =>
            PendingImageAt(pending, file, source) is { } image && ImageMediaType.Of(image.Data, null, image.Name) is { } mediaType
                ? Task.FromResult<MarkdownImageContent?>(new MarkdownImageContent(mediaType, image.Data))
                : reader.ReadAsync(source, file, filter, token);
    }

    /// <summary>The image waiting to be submitted that an address in the GitHub file names, or <see langword="null"/>.</summary>
    private static PastedImage? PendingImageAt(List<PastedImage> pending, GitHubFile file, Uri source) =>
        pending.FirstOrDefault(image =>
            Uri.Compare(new Uri(file.RawAddress, ImageNames.RelativePath(image.Name)), source, UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.Unescaped, StringComparison.Ordinal) == 0);

    /// <summary>
    /// Writes the images a GitHub file waits to submit to the images folder beside the file it is saved as, where its
    /// links find them; one by a name taken there already is left out.
    /// </summary>
    private void WritePendingImagesBeside(List<PastedImage> images, string path)
    {
        if (images.Count == 0 || Path.GetDirectoryName(path) is not { } documentFolder)
        {
            return;
        }
        var folder = Path.Combine(documentFolder, ImageNames.Folder);
        try
        {
            Directory.CreateDirectory(folder);
            foreach (var image in images.Where(i => !File.Exists(Path.Combine(folder, i.Name))))
            {
                File.WriteAllBytes(Path.Combine(folder, image.Name), image.Data);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _error = Loc.F(nameof(Strings.Image_WriteFailed), folder, ex.Message);
        }
    }
}
