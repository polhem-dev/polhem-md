using System.Text.Json;

namespace PolhemMd.Credentials;

/// <summary>
/// Holds secrets in memory and, while the user lets it, keeps them in the site's storage, as plain text, which is all a
/// browser offers.
/// </summary>
internal sealed class SiteCredentialStore : IOptionalCredentialStore
{
    /// <summary>Where the secrets are kept, as one JSON object by account.</summary>
    internal const string SecretsKey = "polhem-md.credentials";

    /// <summary>Set to <c>false</c> while the user does not let the secrets be kept; kept is the default.</summary>
    internal const string KeepKey = "polhem-md.keep-credentials";

    private readonly ISiteStorage _storage;
    private readonly Dictionary<string, string> _secrets;

    public SiteCredentialStore(ISiteStorage storage)
    {
        _storage = storage;
        KeepsSecretsCore = !string.Equals(storage.Get(KeepKey), "false", StringComparison.Ordinal);
        _secrets = KeepsSecretsCore ? Read(storage.Get(SecretsKey)) : new Dictionary<string, string>(StringComparer.Ordinal);
    }

    /// <summary>Raised after the user changed <see cref="KeepsSecrets"/>.</summary>
    public event EventHandler? KeepsSecretsChanged;

    public string Description => Localization.Loc.T(nameof(Localization.Strings.Store_Browser));

    public bool IsPersistent => KeepsSecretsCore;

    public bool KeepsSecrets
    {
        get => KeepsSecretsCore;
        set
        {
            if (value == KeepsSecretsCore)
            {
                return;
            }
            KeepsSecretsCore = value;
            if (value)
            {
                _storage.Remove(KeepKey);
                Write();
            }
            else
            {
                _storage.Set(KeepKey, "false");
                _storage.Remove(SecretsKey);
            }
            KeepsSecretsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private bool KeepsSecretsCore { get; set; }

    public string? Get(string account) => _secrets.TryGetValue(account, out var secret) ? secret : null;

    public void Set(string account, string secret)
    {
        _secrets[account] = secret;
        Write();
    }

    public void Remove(string account)
    {
        if (_secrets.Remove(account))
        {
            Write();
        }
    }

    private void Write()
    {
        if (KeepsSecretsCore)
        {
            _storage.Set(SecretsKey, JsonSerializer.Serialize(_secrets, CredentialJsonContext.Default.DictionaryStringString));
        }
    }

    private static Dictionary<string, string> Read(string? json)
    {
        if (json is not null)
        {
            try
            {
                if (JsonSerializer.Deserialize(json, CredentialJsonContext.Default.DictionaryStringString) is { } kept)
                {
                    return new Dictionary<string, string>(kept, StringComparer.Ordinal);
                }
            }
            catch (JsonException)
            {
                // What cannot be read is dropped: the user enters the keys again, as on a first run.
            }
        }
        return new Dictionary<string, string>(StringComparer.Ordinal);
    }
}
