using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using PolhemMd.AI;
using PolhemMd.Documents;

namespace PolhemMd.GitHub;

/// <summary>
/// Keeps the changes of a GitHub file that are not yet submitted, so they outlive the app, and the copies of changes a
/// conflict kept from being submitted.
/// </summary>
internal sealed class GitHubDraftStore(string draftsFolder, string backupsFolder)
{
    public string BackupsFolder { get; } = backupsFolder;

    /// <summary>The draft kept for the file, with the file as it was when the changes began; <see langword="null"/> when there is none.</summary>
    public (GitHubFileContent Original, string Text)? Load(GitHubFile file)
    {
        try
        {
            var root = JsonNode.Parse(File.ReadAllText(PathFor(file)));
            // The hash names the file; the key inside guards against the rare draft of another file.
            if (root?["key"]?.GetValue<string>() != Key(file) || root["text"]?.GetValue<string>() is not { } text
                || root["original"]?.GetValue<string>() is not { } original || root["blobSha"]?.GetValue<string>() is not { } blobSha
                || root["headOid"]?.GetValue<string>() is not { } headOid)
            {
                return null;
            }
            var hasBom = root["hasBom"]?.GetValue<bool>() ?? false;
            return (new GitHubFileContent(file, new DocumentText(original, hasBom), blobSha, headOid), text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    /// <summary>Keeps the user's text for the file, with the file as it was read, which the text was changed from.</summary>
    public void Save(GitHubFileContent original, string text)
    {
        var root = new JsonObject
        {
            ["key"] = Key(original.File),
            ["blobSha"] = original.BlobSha,
            ["headOid"] = original.HeadOid,
            ["hasBom"] = original.Text.HasByteOrderMark,
            ["original"] = original.Text.Text,
            ["text"] = text,
        };
        DocumentFile.Write(PathFor(original.File), new DocumentText(root.ToJsonString(), false));
    }

    public void Delete(GitHubFile file)
    {
        var path = PathFor(file);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    /// <summary>Writes the user's text to a new Markdown file in the backups folder and returns its path.</summary>
    public string Backup(GitHubFile file, DocumentText text, DateTimeOffset now)
    {
        var stem = Path.GetFileNameWithoutExtension(file.Name);
        var name = $"{file.Repository} {stem} {now.ToLocalTime().ToString("yyyy-MM-dd HHmmss", CultureInfo.InvariantCulture)}";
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

    // Owner and repository names are the same whatever their case; branch and path names are not.
    private static string Key(GitHubFile file) =>
        $"{file.Owner.ToUpperInvariant()}/{file.Repository.ToUpperInvariant()}@{file.Branch}:{file.Path}";

    private string PathFor(GitHubFile file) => Path.Combine(draftsFolder, DocumentKey.TextHash(Key(file)) + ".json");
}
