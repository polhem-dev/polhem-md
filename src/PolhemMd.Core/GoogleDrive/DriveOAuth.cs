using Polhem.OAuth2;

namespace PolhemMd.GoogleDrive;

/// <summary>
/// What every way of asking Google for access to Drive shares: the options of an authorization, how its result reads as
/// a <see cref="DriveAuthorization"/>, and how a failed refresh reads as a <see cref="DriveException"/>.
/// </summary>
internal static class DriveOAuth
{
    /// <summary>
    /// The options of an authorization: the <c>drive.file</c> scope alone, which the picker requires, a refresh token
    /// with <c>access_type=offline</c>, and consent each time, which the picker requires and which makes Google give a
    /// refresh token again on a reconnect.
    /// </summary>
    /// <param name="pick">What the picker after the consent page offers, if it opens.</param>
    /// <param name="clientId">The OAuth client's ID.</param>
    /// <param name="clientSecret">The client's secret, which a Desktop client needs and an iOS client has none of.</param>
    /// <param name="redirectUri">Where Google sends the user back.</param>
    public static GoogleOAuth2Options Options(DrivePick pick, string clientId, string? clientSecret, string redirectUri)
    {
        var options = new GoogleOAuth2Options
        {
            ClientId = clientId,
            // An iOS client has no secret, and the empty one is what the options mean by none.
            ClientSecret = clientSecret ?? string.Empty,
            RedirectUri = redirectUri,
            Scopes = [DriveApp.Scope],
        };
        options.AuthorizationParameters["access_type"] = "offline";
        options.AuthorizationParameters["prompt"] = "consent";
        if (pick == DrivePick.None)
        {
            return options;
        }
        // NOTE: the picker has no parameter that opens it in a given folder. `file_ids` only filters what it lists, and
        // made picking fail in the test of polhem-dev/polhem-md#157.
        options.AuthorizationParameters["trigger_onepick"] = "true";
        if (pick != DrivePick.Folder)
        {
            options.AuthorizationParameters["allow_multiple"] = "true";
        }
        if (pick != DrivePick.Files)
        {
            options.AuthorizationParameters["allow_folder_selection"] = "true";
        }
        options.AuthorizationParameters["mimetypes"] = pick switch
        {
            DrivePick.Folder => DriveApp.FolderMimeType,
            DrivePick.FilesAndFolders => $"{DriveApp.MarkdownMimeType},{DriveApp.FolderMimeType}",
            _ => DriveApp.MarkdownMimeType,
        };
        return options;
    }

    /// <summary>How the authorization ended, with the files the picker returned in the redirect.</summary>
    public static DriveAuthorization ToAuthorization(TokenAuthorizationResult result)
    {
        if (result.IsSuccess)
        {
            var picked = result.CallbackParameters.TryGetValue("picked_file_ids", out var ids) && ids is not null
                ? ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                : [];
            return new DriveAuthorization(DriveAuthorizationStatus.Authorized, result.Token, picked, null);
        }
        return result.Exception switch
        {
            // The user cancelled on Google's page, or the picker found nothing to pick.
            OAuth2Exception { Error: "access_denied" } => DriveAuthorization.Cancelled,
            TimeoutException or OperationCanceledException => DriveAuthorization.Cancelled,
            { } other => DriveAuthorization.Failed(other.Message),
            _ => DriveAuthorization.Failed(string.Empty),
        };
    }

    /// <summary>Runs a refresh and reports its failure as a <see cref="DriveException"/>.</summary>
    /// <exception cref="DriveException">
    /// Google no longer takes the refresh token (<see cref="DriveFailure.ReconnectNeeded"/>), or could not be reached.
    /// </exception>
    public static async Task<TokenResponse> RefreshAsync(Func<Task<TokenResponse>> refresh, CancellationToken cancellationToken)
    {
        try
        {
            return await refresh();
        }
        catch (OAuth2Exception ex) when (ex.Error is "invalid_grant" or "unauthorized_client" or "invalid_client")
        {
            // The refresh token ran out, as it does after seven days while the consent screen is in testing, or the
            // access was removed in the Google Account.
            throw new DriveException(DriveFailure.ReconnectNeeded, ex.Message, ex);
        }
        catch (OAuth2Exception ex)
        {
            throw new DriveException(DriveFailure.Other, ex.Message, ex);
        }
        catch (HttpRequestException ex)
        {
            throw new DriveException(DriveFailure.Other, ex.Message, ex);
        }
        catch (System.Text.Json.JsonException ex)
        {
            throw new DriveException(DriveFailure.Other, ex.Message, ex);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DriveException(DriveFailure.Other, "Google did not answer in time.", ex);
        }
    }
}
