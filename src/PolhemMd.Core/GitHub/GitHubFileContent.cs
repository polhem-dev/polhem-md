using PolhemMd.Documents;

namespace PolhemMd.GitHub;

/// <summary>A file's text as it is in a commit, and the ids that tell later whether it changed.</summary>
/// <param name="File">The file.</param>
/// <param name="Text">Its text, and whether it had a byte order mark.</param>
/// <param name="BlobSha">The id of the file's content, which changes when its content does.</param>
/// <param name="HeadOid">The commit the branch pointed to when the file was read.</param>
internal sealed record GitHubFileContent(GitHubFile File, DocumentText Text, string BlobSha, string HeadOid);
