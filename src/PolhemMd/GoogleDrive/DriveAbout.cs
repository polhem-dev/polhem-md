namespace PolhemMd.GoogleDrive;

/// <summary>The fields of Drive's <c>about</c> resource the app asks for: who the connected account is.</summary>
internal sealed class DriveAbout
{
    public DriveUser? User { get; set; }
}
