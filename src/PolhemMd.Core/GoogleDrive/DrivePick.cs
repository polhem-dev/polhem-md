namespace PolhemMd.GoogleDrive;

/// <summary>What Google's picker offers to pick in an authorization, if it shows at all.</summary>
internal enum DrivePick
{
    /// <summary>No picker: the authorization only connects the app.</summary>
    None,

    /// <summary>Markdown files, several at once.</summary>
    Files,

    /// <summary>One folder.</summary>
    Folder,

    /// <summary>Markdown files and folders, several at once, as importing into a Drive workspace does.</summary>
    FilesAndFolders,
}
