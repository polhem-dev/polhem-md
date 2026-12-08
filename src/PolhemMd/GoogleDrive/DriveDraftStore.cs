using System.Globalization;
using System.Text.Json;
using PolhemMd.AI;
using PolhemMd.Documents;

namespace PolhemMd.GoogleDrive;

/// <summary>
/// Keeps the changes to a Drive file that are not yet uploaded, so they outlive the app and a time offline, and the
/// copies of changes a conflict kept from being uploaded.
/// </summary>
internal sealed class DriveDraftStore(string draftsFolder, string backupsFolder)
{
    public string BackupsFolder { get; } = backupsFolder;

    /// <summary>The draft kept for the file, with the file as it was when the changes began; <see langword="null"/> when there is none.</summary>
    public (DriveFileContent Original, string Text)? Load(string fileId)
    {
        try
        {
            var draft = JsonSerializer.Deserialize(File.ReadAllText(PathFor(fileId)), DriveJsonContext.Default.DriveDraft);
            // The hash names the file; the ID inside guards against the rare draft of another file.
            if (draft is null || draft.FileId != fileId || draft.Revision.Length == 0)
            {
                return null;
            }
            return (new DriveFileContent(new DriveFile(fileId, draft.Name, draft.Revision) { Parent = draft.Parent }, new DocumentText(draft.Original, draft.HasBom)), draft.Text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>Keeps the user's text for the file, with the file as it was read, which the text was changed from.</summary>
    public void Save(DriveFileContent original, string text)
    {
        var draft = new DriveDraft
        {
            FileId = original.File.Id,
            Name = original.File.Name,
            Parent = original.File.Parent,
            Revision = original.File.Revision,
            HasBom = original.Text.HasByteOrderMark,
            Original = original.Text.Text,
            Text = text,
        };
        DocumentFile.Write(PathFor(original.File.Id), new DocumentText(JsonSerializer.Serialize(draft, DriveJsonContext.Default.DriveDraft), false));
    }

    /// <summary>Drops the draft kept for the file.</summary>
    public void Delete(string fileId)
    {
        var path = PathFor(fileId);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    /// <summary>Writes the user's text to a new Markdown file in the backups folder and returns its path.</summary>
    public string Backup(DriveFile file, DocumentText text, DateTimeOffset now)
    {
        var stem = Path.GetFileNameWithoutExtension(file.Name);
        var name = $"{stem} {now.ToLocalTime().ToString("yyyy-MM-dd HHmmss", CultureInfo.InvariantCulture)}";
        var invalid = Path.GetInvalidFileNameChars();
        name = new string([.. name.Select(c => invalid.Contains(c) ? '-' : c)]);
        var path = Path.Combine(BackupsFolder, name + ".md");
        var number = 1;
        while (File.Exists(path))
        {
            number++;
            path = Path.Combine(BackupsFolder, $"{name} {number}.md");
        }
        DocumentFile.Write(path, text);
        return path;
    }

    private string PathFor(string fileId) => Path.Combine(draftsFolder, DocumentKey.TextHash(fileId) + ".json");
}
