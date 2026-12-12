using PolhemMd.Documents;

namespace PolhemMd.Folders;

/// <summary>What is directly in a folder handed over without a path, as <see cref="IStoredFolder.ListAsync"/> gives it.</summary>
/// <param name="Folders">The folders in it.</param>
/// <param name="Files">The files in it, whatever their kind.</param>
internal sealed record StoredFolderItems(IReadOnlyList<IStoredFolder> Folders, IReadOnlyList<IStoredFile> Files);
