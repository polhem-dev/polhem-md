namespace PolhemMd.GoogleDrive;

/// <summary>What a <see cref="DrivePick"/> is called outside the app.</summary>
internal static class DrivePickExtensions
{
    /// <summary>The name <c>main.js</c> and the sign-in service know a pick by, which <see cref="DrivePick.None"/> has none of.</summary>
    public static string ToName(this DrivePick pick) => pick switch
    {
        DrivePick.Files => "files",
        DrivePick.Folder => "folder",
        DrivePick.FilesAndFolders => "filesAndFolders",
        _ => throw new ArgumentOutOfRangeException(nameof(pick), pick, "Nothing is picked."),
    };
}
