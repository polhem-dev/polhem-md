using System.Collections.Concurrent;

namespace PolhemMd.Credentials;

/// <summary>Holds secrets for this run only, where the system offers no credential store.</summary>
internal sealed class InMemoryCredentialStore : ICredentialStore
{
    private readonly ConcurrentDictionary<string, string> _secrets = new(StringComparer.Ordinal);

    public string Description => Localization.Loc.T(nameof(Localization.Strings.Store_Memory));

    public bool IsPersistent => false;

    public string? Get(string account) => _secrets.TryGetValue(account, out var secret) ? secret : null;

    public void Set(string account, string secret) => _secrets[account] = secret;

    public void Remove(string account) => _secrets.TryRemove(account, out _);
}
