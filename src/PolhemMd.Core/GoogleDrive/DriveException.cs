namespace PolhemMd.GoogleDrive;

/// <summary>A request to Google Drive failed; <see cref="Failure"/> says why, and the message says it in Google's words.</summary>
public sealed class DriveException : Exception
{
    internal DriveException(DriveFailure failure, string message, Exception? inner = null)
        : base(message, inner) => Failure = failure;

    internal DriveFailure Failure { get; }
}
