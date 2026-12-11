namespace PolhemMd.GitHub;

/// <summary>A sign-in in progress: the code the user enters on GitHub, and how often the app may ask whether they did.</summary>
/// <param name="DeviceCode">The code the app asks for the token with; never shown.</param>
/// <param name="UserCode">The code the user types on GitHub.</param>
/// <param name="VerificationUri">The page the user types it on.</param>
/// <param name="Interval">How long to wait between asks.</param>
/// <param name="ExpiresAt">When the codes stop working.</param>
internal sealed record GitHubDeviceCode(string DeviceCode, string UserCode, Uri VerificationUri, TimeSpan Interval, DateTimeOffset ExpiresAt);
