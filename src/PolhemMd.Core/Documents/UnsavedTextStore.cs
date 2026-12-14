using System.Text.Json;

namespace PolhemMd.Documents;

/// <summary>
/// Keeps the text of the documents that nothing else writes or keeps, one file each in a folder, so that the web app has
/// them again after the page is reloaded or closed (polhem-dev/polhem-md#304).
/// </summary>
internal sealed class UnsavedTextStore(string folder)
{
    /// <summary>The texts kept, the one kept first first. A file that cannot be read is left out.</summary>
    public IReadOnlyList<UnsavedText> LoadAll()
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }
        var texts = new List<UnsavedText>();
        foreach (var path in Directory.EnumerateFiles(folder, "*.json"))
        {
            try
            {
                if (JsonSerializer.Deserialize(File.ReadAllText(path), UnsavedTextJsonContext.Default.UnsavedText) is { Id.Length: > 0 } text
                    && string.Equals(Path.GetFileNameWithoutExtension(path), text.Id, StringComparison.Ordinal))
                {
                    texts.Add(text);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                // A file that cannot be read gives nothing back, and the others still come back.
            }
        }
        return [.. texts.OrderBy(t => t.Kept)];
    }

    /// <summary>Keeps the text, in place of what was kept under its ID before.</summary>
    public void Save(UnsavedText text) =>
        DocumentFile.Write(PathFor(text.Id), new DocumentText(JsonSerializer.Serialize(text, UnsavedTextJsonContext.Default.UnsavedText), false));

    /// <summary>Drops the text kept under the ID, if any.</summary>
    public void Delete(string id)
    {
        var path = PathFor(id);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private string PathFor(string id) => Path.Combine(folder, id + ".json");
}
