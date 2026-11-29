using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using PolhemMd.Documents;

namespace PolhemMd.AI;

/// <summary>
/// Keeps each document's conversation in the app's data folder, one file per document, named after a hash of the
/// document's path. Nothing is written next to the document, so moving or renaming it starts a new conversation.
/// </summary>
internal sealed class ChatHistoryStore(string folder)
{
    public string Folder { get; } = folder;

    /// <summary>Returns the conversation kept for the document, or <see langword="null"/> when there is none or it cannot be read.</summary>
    public IReadOnlyList<ChatMessage>? Load(string documentPath)
    {
        try
        {
            using var stream = File.OpenRead(PathFor(documentPath));
            var root = JsonNode.Parse(stream);
            // The hash names the file; the path inside guards against the rare file of another document.
            if (root?["documentPath"]?.GetValue<string>() is not { } saved || !Workspace.PathsEqual(saved, documentPath)
                || root["messages"] is not JsonArray messages)
            {
                return null;
            }
            return messages.Deserialize<List<ChatMessage>>(AIJsonUtilities.DefaultOptions);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>Keeps the conversation for the document; an empty one removes what was kept.</summary>
    public void Save(string documentPath, IReadOnlyList<ChatMessage> messages)
    {
        if (messages.Count == 0)
        {
            Delete(documentPath);
            return;
        }
        var root = new JsonObject
        {
            ["documentPath"] = documentPath,
            ["messages"] = JsonSerializer.SerializeToNode(messages, AIJsonUtilities.DefaultOptions),
        };
        DocumentFile.Write(PathFor(documentPath), new DocumentText(root.ToJsonString(), false));
    }

    public void Delete(string documentPath)
    {
        var path = PathFor(documentPath);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    /// <summary>The file for a document. Paths that the file system treats as one share a file.</summary>
    internal string PathFor(string documentPath)
    {
        var key = Path.GetFullPath(documentPath);
        if (!OperatingSystem.IsLinux())
        {
            key = key.ToUpperInvariant();
        }
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
        return Path.Combine(Folder, hash + ".json");
    }
}
