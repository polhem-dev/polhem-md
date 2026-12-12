using Polhem.Markdown;
using PolhemMd.GitHub;
using PolhemMd.GoogleDrive;

namespace PolhemMd.Documents;

/// <summary>
/// One Markdown text and the file it belongs to: what the user is editing, what was last read from or written to disk,
/// and whether the two differ.
/// </summary>
internal sealed class MarkdownDocument
{
    private DocumentText? _pendingDiskText;
    private readonly List<PastedImage> _pendingImages = [];
    private string? _titleSource;
    private string? _title;

    private MarkdownDocument(string? path, DocumentText saved)
    {
        Path = path;
        Saved = saved;
        Text = saved.Text;
    }

    /// <summary>The full path of the file, or <see langword="null"/> for a document that was never saved.</summary>
    public string? Path { get; private set; }

    /// <summary>The web address the document was read from, until it is saved as a file; <see langword="null"/> otherwise.</summary>
    public Uri? Address { get; private set; }

    /// <summary>
    /// The GitHub file the document was read from to edit, as it was read or last submitted; <see langword="null"/> for any
    /// other document. Such a document is changed here and submitted to GitHub, not saved.
    /// </summary>
    public GitHubFileContent? GitHub { get; private set; }

    /// <summary>
    /// The Google Drive file the document was read from, as it was read or last uploaded; <see langword="null"/> for any
    /// other document. Such a document is changed here and uploaded to Drive, not saved to a file.
    /// </summary>
    public DriveFileContent? Drive { get; private set; }

    /// <summary>
    /// The file the system handed the app without a path, which the document is read from and saved to;
    /// <see langword="null"/> for any other document.
    /// </summary>
    public IStoredFile? Stored { get; private set; }

    /// <summary>
    /// Whether the document is one read from the web to read, which is not changed until saved as a file. A GitHub file
    /// read to edit is not.
    /// </summary>
    public bool IsReadOnly => Address is not null && GitHub is null;

    /// <summary>
    /// The images pasted into a GitHub file that wait to be submitted with it, in the images folder beside it; empty for
    /// any other document, whose images are written to disk at once.
    /// </summary>
    public IReadOnlyList<PastedImage> PendingImages => _pendingImages;

    /// <summary>The text as the user has it now.</summary>
    public string Text { get; set; }

    /// <summary>The text as it was last read from or written to disk.</summary>
    public DocumentText Saved { get; private set; }

    /// <summary>Whether the text has changes that are not on disk.</summary>
    public bool IsDirty => !string.Equals(Text, Saved.Text, StringComparison.Ordinal);

    /// <summary>Whether the file was found missing the last time the disk was checked.</summary>
    public bool IsMissingOnDisk { get; private set; }

    /// <summary>The file name, or "Untitled" in the interface language for a document that was never saved.</summary>
    public string DisplayName
    {
        get
        {
            if (Path is not null)
            {
                return System.IO.Path.GetFileName(Path);
            }
            if (Drive is { } drive)
            {
                return drive.File.Name;
            }
            if (Stored is { } stored)
            {
                return stored.Name;
            }
            return Address is not null ? RemoteAddress.DisplayName(Address) : Localization.Loc.T(nameof(Localization.Strings.Document_Untitled));
        }
    }

    /// <summary>
    /// The <c>title</c> of the text's front matter as the user has it now, or <see langword="null"/> when it has none.
    /// </summary>
    public string? Title
    {
        get
        {
            var text = Text;
            if (!ReferenceEquals(text, _titleSource))
            {
                _title = TitleOf(text);
                _titleSource = text;
            }
            return _title;
        }
    }

    /// <summary>
    /// The name the document goes by in its tab, the window and File > Open Recent: its front matter's title, or else
    /// <see cref="DisplayName"/>.
    /// </summary>
    public string Name => Title ?? DisplayName;

    /// <summary>
    /// The <c>title</c> of the front matter of <paramref name="text"/> on one line, or <see langword="null"/> when there is
    /// none or it is blank.
    /// </summary>
    public static string? TitleOf(string text) =>
        MarkdownFrontMatter.Read(text).Title is { } title
        && string.Join(' ', title.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) is { Length: > 0 } line
            ? line
            : null;

    public static MarkdownDocument CreateUntitled() => new(null, new DocumentText(string.Empty, false));

    /// <summary>A document read from the web at <paramref name="address"/>, read-only until it is saved as a file.</summary>
    public static MarkdownDocument FromAddress(Uri address, string text) => new(null, new DocumentText(text, false)) { Address = address };

    /// <summary>
    /// A GitHub file read to edit, with <paramref name="text"/> as the user's text when they had changed it before; the
    /// document reads as changed until the text is submitted.
    /// </summary>
    public static MarkdownDocument FromGitHub(GitHubFileContent content, string? text = null, IEnumerable<PastedImage>? images = null)
    {
        var document = new MarkdownDocument(null, content.Text) { Address = content.File.RawAddress, GitHub = content, Text = text ?? content.Text.Text };
        document._pendingImages.AddRange(images ?? []);
        return document;
    }

    /// <summary>
    /// Takes the file as it is on GitHub after the text was submitted, or after it was read again; the images that
    /// waited went with the text.
    /// </summary>
    public void TakeGitHub(GitHubFileContent content)
    {
        GitHub = content;
        Address = content.File.RawAddress;
        Saved = content.Text;
        _pendingImages.Clear();
    }

    /// <summary>
    /// A Google Drive file read to edit, with <paramref name="text"/> as the user's text when they had changed it before;
    /// the document reads as changed until the text is uploaded.
    /// </summary>
    public static MarkdownDocument FromDrive(DriveFileContent content, string? text = null) =>
        new(null, content.Text) { Drive = content, Text = text ?? content.Text.Text };

    /// <summary>Takes the Drive file as it is after the text was uploaded, or after it was read again.</summary>
    public void TakeDrive(DriveFileContent content)
    {
        Drive = content;
        Saved = content.Text;
    }

    /// <summary>Takes the Drive file read again after it changed elsewhere, its text in place of the user's.</summary>
    public void ReloadDrive(DriveFileContent content)
    {
        TakeDrive(content);
        Text = content.Text.Text;
    }

    /// <summary>Keeps an image pasted into a GitHub file until the text is submitted.</summary>
    public void AddPendingImage(PastedImage image) => _pendingImages.Add(image);

    /// <summary>
    /// The images that wait to be submitted that the text still links to, by their paths in the repository. An image
    /// pasted and then taken out of the text is left behind.
    /// </summary>
    public Dictionary<string, byte[]> ImagesToSubmit()
    {
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        if (GitHub is { } content)
        {
            foreach (var image in _pendingImages.Where(i => Text.Contains(ImageNames.RelativePath(i.Name), StringComparison.Ordinal)))
            {
                files[content.File.Beside(ImageNames.RelativePath(image.Name))] = image.Data;
            }
        }
        return files;
    }

    /// <summary>Reads a file the system handed the app without a path.</summary>
    public static async Task<MarkdownDocument> LoadStoredAsync(IStoredFile file, CancellationToken cancellationToken = default) =>
        new(null, DocumentFile.Decode(await file.ReadAsync(cancellationToken))) { Stored = file };

    /// <summary>Writes the text to <see cref="Stored"/>.</summary>
    /// <exception cref="InvalidOperationException">The document has no such file.</exception>
    public async Task SaveStoredAsync(CancellationToken cancellationToken = default)
    {
        if (Stored is null)
        {
            throw new InvalidOperationException("The document has no stored file.");
        }
        var written = new DocumentText(Text, Saved.HasByteOrderMark);
        await Stored.WriteAsync(DocumentFile.Encode(written), cancellationToken);
        Saved = written;
    }

    /// <summary>Writes the text to a new file the system handed the app without a path, which becomes the document's file.</summary>
    public async Task SaveAsStoredAsync(IStoredFile file, CancellationToken cancellationToken = default)
    {
        var written = new DocumentText(Text, Saved.HasByteOrderMark);
        await file.WriteAsync(DocumentFile.Encode(written), cancellationToken);
        Saved = written;
        Stored = file;
        Path = null;
        Address = null;
        GitHub = null;
        Drive = null;
        _pendingImages.Clear();
        IsMissingOnDisk = false;
        _pendingDiskText = null;
    }

    public static MarkdownDocument Load(string path)
    {
        var fullPath = System.IO.Path.GetFullPath(path);
        return new MarkdownDocument(fullPath, DocumentFile.Read(fullPath));
    }

    /// <summary>Writes the text to <see cref="Path"/>.</summary>
    /// <exception cref="InvalidOperationException">The document has no path yet; use <see cref="SaveAs"/>.</exception>
    public void Save()
    {
        if (Path is null)
        {
            throw new InvalidOperationException("The document has no file yet.");
        }
        Write(Path);
    }

    /// <summary>Writes the text to a new file, which becomes the document's file.</summary>
    public void SaveAs(string path)
    {
        var fullPath = System.IO.Path.GetFullPath(path);
        Write(fullPath);
        Path = fullPath;
        Stored = null;
        // Saved as a file, the document is the user's own to change; links and images now resolve beside the file.
        Address = null;
        GitHub = null;
        Drive = null;
        _pendingImages.Clear();
    }

    /// <summary>
    /// Compares the file on disk with what was last read or written, and tells whether another program changed it.
    /// </summary>
    /// <remarks>
    /// The content is compared rather than the time stamp, so the document's own saves are never taken for a change,
    /// whatever events the file system reports for them.
    /// </remarks>
    public DiskState CheckDisk()
    {
        if (Path is null)
        {
            return DiskState.Unchanged;
        }
        if (!File.Exists(Path))
        {
            IsMissingOnDisk = true;
            return DiskState.Missing;
        }

        DocumentText onDisk;
        try
        {
            onDisk = DocumentFile.Read(Path);
        }
        catch (IOException)
        {
            // Another program may still be writing it; its next event brings the finished file.
            return DiskState.Unchanged;
        }

        IsMissingOnDisk = false;
        if (string.Equals(onDisk.Text, Saved.Text, StringComparison.Ordinal))
        {
            return DiskState.Unchanged;
        }
        _pendingDiskText = onDisk;
        return DiskState.Changed;
    }

    /// <summary>Replaces the text with the file's content that the last <see cref="CheckDisk"/> found changed.</summary>
    public void AcceptDiskChange()
    {
        if (_pendingDiskText is { } onDisk)
        {
            Saved = onDisk;
            Text = onDisk.Text;
            _pendingDiskText = null;
        }
    }

    /// <summary>Keeps the user's text after a change on disk: it stays dirty, and its next save replaces the file.</summary>
    public void KeepOwnVersion()
    {
        if (_pendingDiskText is { } onDisk)
        {
            // What is on disk is now the base the text differs from, so the document reads as dirty until saved.
            Saved = onDisk;
            _pendingDiskText = null;
        }
    }

    private void Write(string path)
    {
        var text = Text;
        var written = new DocumentText(text, Saved.HasByteOrderMark);
        DocumentFile.Write(path, written);
        Saved = written;
        IsMissingOnDisk = false;
        _pendingDiskText = null;
    }
}
