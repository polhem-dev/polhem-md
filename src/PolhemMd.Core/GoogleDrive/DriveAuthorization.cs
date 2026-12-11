using Polhem.OAuth2;

namespace PolhemMd.GoogleDrive;

/// <summary>The end of an authorization in the browser.</summary>
/// <param name="Status">How it ended.</param>
/// <param name="Token">The tokens Google gave, when the user allowed the app.</param>
/// <param name="PickedFileIds">The IDs of the files the user picked, in the order Google gave them.</param>
/// <param name="Error">What went wrong, when it failed.</param>
internal sealed record DriveAuthorization(DriveAuthorizationStatus Status, TokenResponse? Token, IReadOnlyList<string> PickedFileIds, string? Error)
{
    public static DriveAuthorization Cancelled { get; } = new(DriveAuthorizationStatus.Cancelled, null, [], null);

    public static DriveAuthorization Failed(string error) => new(DriveAuthorizationStatus.Failed, null, [], error);
}
