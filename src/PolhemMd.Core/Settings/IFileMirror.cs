namespace PolhemMd.Settings;

/// <summary>Somewhere files are copied to and read back from in a later run, such as a browser's IndexedDB.</summary>
internal interface IFileMirror
{
    /// <summary>Every file kept, by its path relative to the folder mirrored, with <c>/</c> between folders.</summary>
    Task<IReadOnlyDictionary<string, byte[]>> LoadAsync();

    /// <summary>Keeps the file's bytes under its relative path, replacing what was kept there.</summary>
    Task PutAsync(string path, byte[] bytes);

    /// <summary>Removes the file kept under its relative path; removing one that is not kept does nothing.</summary>
    Task DeleteAsync(string path);
}
