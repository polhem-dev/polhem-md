using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Settings;

namespace PolhemMd;

/// <summary>
/// Where the browser keeps what the app would keep on disk: the data folder's files in IndexedDB, and the keys and
/// sign-ins in localStorage, through the functions <c>main.js</c> gives the app.
/// </summary>
internal sealed partial class BrowserData : IFileMirror, ISiteStorage
{
    public static BrowserData Instance { get; } = new();

    /// <summary>Copies what changed in the data folder to IndexedDB every second, one copy at a time.</summary>
    public static void KeepSynced(FolderMirror mirror)
    {
        var syncing = false;
        DispatcherTimer.Run(
            () =>
            {
                if (!syncing)
                {
                    syncing = true;
                    _ = SyncAsync();
                }
                return true;
            },
            TimeSpan.FromSeconds(1));

        async Task SyncAsync()
        {
            try
            {
                await mirror.SyncAsync();
            }
            catch (Exception ex) when (ex is JSException or IOException)
            {
                // Boundary: the next run tries again; the browser keeps what it kept before.
                Console.WriteLine($"Data not saved: {ex.Message}");
            }
            finally
            {
                syncing = false;
            }
        }
    }

    public async Task<IReadOnlyDictionary<string, byte[]>> LoadAsync()
    {
        var json = await LoadFiles();
        var files = JsonSerializer.Deserialize(json, CredentialJsonContext.Default.DictionaryStringString) ?? [];
        return files.ToDictionary(file => file.Key, file => Convert.FromBase64String(file.Value), StringComparer.Ordinal);
    }

    public Task PutAsync(string path, byte[] bytes) => PutFile(path, Convert.ToBase64String(bytes));

    public Task DeleteAsync(string path) => DeleteFile(path);

    public string? Get(string key) => GetItem(key);

    public void Set(string key, string value) => SetItem(key, value);

    public void Remove(string key) => RemoveItem(key);

    [JSImport("loadFiles", "main.js")]
    private static partial Task<string> LoadFiles();

    [JSImport("putFile", "main.js")]
    private static partial Task PutFile(string path, string base64);

    [JSImport("deleteFile", "main.js")]
    private static partial Task DeleteFile(string path);

    [JSImport("getItem", "main.js")]
    private static partial string? GetItem(string key);

    [JSImport("setItem", "main.js")]
    private static partial void SetItem(string key, string value);

    [JSImport("removeItem", "main.js")]
    private static partial void RemoveItem(string key);
}
