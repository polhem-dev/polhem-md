using PolhemMd.Documents;

namespace PolhemMd.GoogleDrive;

/// <summary>A Drive file's text as it is at the revision the file names.</summary>
/// <param name="File">The file, with the revision the text belongs to.</param>
/// <param name="Text">Its text, and whether it had a byte order mark.</param>
internal sealed record DriveFileContent(DriveFile File, DocumentText Text);
