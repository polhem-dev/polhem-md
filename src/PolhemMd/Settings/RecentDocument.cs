using System.Text.Json.Serialization;

namespace PolhemMd.Settings;

/// <summary>A document opened lately, which File > Open Recent opens again.</summary>
internal sealed class RecentDocument : SavedDocument
{
    /// <summary>
    /// The bookmark of <see cref="SavedDocument.Path"/> on macOS, which finds the file after it is moved or renamed, and
    /// lets a sandboxed app read it again in a later run; <see langword="null"/> elsewhere.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Bookmark { get; set; }

    /// <summary>Whether a GitHub file is on its repository's default branch, which its name in the menu then leaves out.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool OnDefaultBranch { get; set; }
}
