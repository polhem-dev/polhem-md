using System.Reflection;
using Avalonia.Platform.Storage;
using PolhemMd.Documents;
using PolhemMd.Folders;
using PolhemMd.Localization;

namespace PolhemMd.UnitTests.Documents;

/// <summary>
/// Failures of the system's storage, such as Java's "Permission Denial" on Android, reach the user as a message in the
/// app's language rather than as the platform's own text (polhem-dev/polhem-md#282).
/// </summary>
public sealed class StorageItemFailureTests
{
    private const string PlatformText = "Permission Denial: opening provider requires ACTION_OPEN_DOCUMENT";

    [Fact(DisplayName = "A file the system refuses to read or write says so in the app's language")]
    public async Task File()
    {
        var file = StorageItemFile.InFolder(Failing<IStorageFile>());

        var read = await Assert.ThrowsAsync<IOException>(() => file.ReadAsync(TestContext.Current.CancellationToken));
        Assert.Equal(Loc.T(nameof(Strings.Stored_ReadFailed)), read.Message);
        Assert.Equal(PlatformText, read.InnerException?.Message);

        var write = await Assert.ThrowsAsync<IOException>(() => file.WriteAsync([1], TestContext.Current.CancellationToken));
        Assert.Equal(Loc.T(nameof(Strings.Stored_WriteFailed)), write.Message);
        Assert.Equal(PlatformText, write.InnerException?.Message);
    }

    [Fact(DisplayName = "A folder the system refuses to list says so in the app's language")]
    public async Task Folder()
    {
        var folder = await StorageItemFolder.CreateAsync(Failing<IStorageFolder>());

        var list = await Assert.ThrowsAsync<IOException>(() => folder.ListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(Loc.T(nameof(Strings.Stored_ListFailed)), list.Message);
        Assert.Equal(PlatformText, list.InnerException?.Message);
    }

    [Fact(DisplayName = "A file or folder opened again by its bookmark is called by the name it was picked with")]
    public async Task NameOfBookmark()
    {
        var storage = Failing<IStorageProvider>();

        var file = await StorageItemFile.OpenAsync(storage, "bookmark", name: "notes.md");
        var folder = await StorageItemFolder.OpenAsync(storage, "bookmark", name: "Notes");

        Assert.Equal("notes.md", file?.Name);
        Assert.Equal("Notes", folder?.Name);
        Assert.Equal("document:18", (await StorageItemFile.OpenAsync(storage, "bookmark"))?.Name);
    }

    private static T Failing<T>() where T : class => DispatchProxy.Create<T, FailingStorage>();

    /// <summary>
    /// The system's storage, and items in it whose every call fails as the platform's storage does, with an exception
    /// the app cannot name.
    /// </summary>
    public class FailingStorage : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod?.Name switch
        {
            // Android calls a file it no longer lets the app reach by its document id.
            "get_Name" => "document:18",
            "get_Path" => new Uri("content://provider/document%3A18"),
            "OpenFileBookmarkAsync" => Task.FromResult<IStorageBookmarkFile?>(Failing<IStorageBookmarkFile>()),
            "OpenFolderBookmarkAsync" => Task.FromResult<IStorageBookmarkFolder?>(Failing<IStorageBookmarkFolder>()),
            "OpenReadAsync" => Task.FromException<Stream>(new InvalidOperationException(PlatformText)),
            "OpenWriteAsync" => Task.FromException<Stream>(new InvalidOperationException(PlatformText)),
            "GetItemsAsync" => Items(),
            _ => throw new NotSupportedException(targetMethod?.Name),
        };

        private static async IAsyncEnumerable<IStorageItem> Items()
        {
            await Task.FromException(new InvalidOperationException(PlatformText));
            yield break;
        }
    }
}
