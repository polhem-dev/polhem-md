using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using PolhemMd.AI;
using PolhemMd.Documents;

namespace PolhemMd.GitHub;

/// <summary>
/// Keeps the changes of a GitHub file that are not yet submitted, the images pasted into it among them, so they outlive
/// the app, and the copies of changes a conflict kept from being submitted.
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

    /// <summary>The images pasted into the file that wait to be submitted with it, as <see cref="SaveImage"/> kept them.</summary>
    public IReadOnlyList<PastedImage> LoadImages(GitHubFile file)
    {
        var folder = ImagesFor(file);
        try
        {
            return Directory.Exists(folder)
                ? [.. Directory.EnumerateFiles(folder).Order(StringComparer.Ordinal).Select(path => new PastedImage(Path.GetFileName(path), File.ReadAllBytes(path)))]
                : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>Keeps an image pasted into the file until it is submitted, so it outlives the app as the text does.</summary>
    public void SaveImage(GitHubFile file, PastedImage image)
    {
        var folder = ImagesFor(file);
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, SafeName(image.Name)), image.Data);
    }

    /// <summary>Drops the draft kept for the file, and the images that waited with it.</summary>
    public void Delete(GitHubFile file)
    {
        var path = PathFor(file);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
        var images = ImagesFor(file);
        if (Directory.Exists(images))
        {
            Directory.Delete(images, recursive: true);
        }
    }

    /// <summary>
    /// Writes the user's text to a new Markdown file in the backups folder and returns its path. The images pasted into
    /// it go to the images folder beside it, where its links find them; one by a name taken there already is left out.
    /// </summary>
    public string Backup(GitHubFile file, DocumentText text, IReadOnlyList<PastedImage> images, DateTimeOffset now)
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
        if (images.Count > 0)
        {
            var folder = Path.Combine(BackupsFolder, ImageNames.Folder);
            Directory.CreateDirectory(folder);
            foreach (var image in images)
            {
                var imagePath = Path.Combine(folder, SafeName(image.Name));
                if (!File.Exists(imagePath))
                {
                    File.WriteAllBytes(imagePath, image.Data);
                }
            }
        }
        return path;
    }

    /// <summary>The name alone, so a name that came with a folder in it cannot write outside the folder it is meant for.</summary>
    private static string SafeName(string name) =>
        Path.GetFileName(name) is { Length: > 0 } safe && safe == name ? safe : throw new ArgumentException($"Not a file name: {name}", nameof(name));

    // Owner and repository names are the same whatever their case; branch and path names are not.
    private static string Key(GitHubFile file) =>
        $"{file.Owner.ToUpperInvariant()}/{file.Repository.ToUpperInvariant()}@{file.Branch}:{file.Path}";

    private string PathFor(GitHubFile file) => Path.Combine(draftsFolder, DocumentKey.TextHash(Key(file)) + ".json");

    private string ImagesFor(GitHubFile file) => Path.Combine(draftsFolder, DocumentKey.TextHash(Key(file)) + ".images");
}
