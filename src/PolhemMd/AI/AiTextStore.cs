using System.Text.Json;
using System.Text.Json.Nodes;
using PolhemMd.Documents;

namespace PolhemMd.AI;

/// <summary>
/// Keeps which parts of each saved document the AI wrote, in the app's data folder. What is kept applies only to the
/// text it was saved with, so a document changed by another program shows no AI text.
/// </summary>
internal sealed class AiTextStore(string folder)
{
    public string Folder { get; } = folder;

    /// <summary>The ranges kept for the document when they were saved with this text; otherwise none.</summary>
    public IReadOnlyList<(int Start, int Length)> Load(string documentPath, string text)
    {
        try
        {
            using var stream = File.OpenRead(PathFor(documentPath));
            var root = JsonNode.Parse(stream);
            if (root?["documentPath"]?.GetValue<string>() is not { } saved || !AppSession.PathsEqual(saved, documentPath)
                || root["textHash"]?.GetValue<string>() != DocumentKey.TextHash(text) || root["ranges"] is not JsonArray ranges)
            {
                return [];
            }
            var result = new List<(int Start, int Length)>();
            foreach (var range in ranges.OfType<JsonArray>())
            {
                if (range is [JsonValue first, JsonValue second] && first.TryGetValue<int>(out var start)
                    && second.TryGetValue<int>(out var length) && start >= 0 && length > 0 && start + length <= text.Length)
                {
                    result.Add((start, length));
                }
            }
            return result;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
            or InvalidOperationException)
        {
            return [];
        }
    }

    /// <summary>Keeps the ranges with the text they apply to; none removes what was kept.</summary>
    public void Save(string documentPath, string text, IReadOnlyList<(int Start, int Length)> ranges)
    {
        if (ranges.Count == 0)
        {
            var path = PathFor(documentPath);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
            return;
        }
        var root = new JsonObject
        {
            ["documentPath"] = documentPath,
            ["textHash"] = DocumentKey.TextHash(text),
            ["ranges"] = new JsonArray([.. ranges.Select(r => (JsonNode)new JsonArray(r.Start, r.Length))]),
        };
        DocumentFile.Write(PathFor(documentPath), new DocumentText(root.ToJsonString(), false));
    }

    internal string PathFor(string documentPath) => Path.Combine(Folder, DocumentKey.FileName(documentPath));
}
