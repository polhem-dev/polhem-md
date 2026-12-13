using PolhemMd.Credentials;

namespace PolhemMd.UnitTests.Credentials;

/// <summary>The secrets a browser keeps in its site storage while the user lets it.</summary>
public sealed class SiteCredentialStoreTests
{
    [Fact(DisplayName = "Secrets are kept by default and read again by a later store")]
    public void KeepsByDefault()
    {
        var storage = new MapStorage();
        var store = new SiteCredentialStore(storage);
        Assert.True(store.KeepsSecrets);
        Assert.True(store.IsPersistent);

        store.Set("a", "1");
        store.Set("b", "2");
        store.Remove("b");
        store.Remove("missing");

        var later = new SiteCredentialStore(storage);
        Assert.Equal("1", later.Get("a"));
        Assert.Null(later.Get("b"));
    }

    [Fact(DisplayName = "Turned off, the kept secrets are removed and new ones stay in memory; turned on, they are kept again")]
    public void TurnedOffAndOn()
    {
        var storage = new MapStorage();
        var store = new SiteCredentialStore(storage);
        store.Set("a", "1");

        store.KeepsSecrets = false;
        Assert.False(store.IsPersistent);
        Assert.False(storage.ContainsKey(SiteCredentialStore.SecretsKey));
        store.Set("b", "2");
        Assert.Equal("2", store.Get("b"));
        Assert.False(storage.ContainsKey(SiteCredentialStore.SecretsKey));

        var later = new SiteCredentialStore(storage);
        Assert.False(later.KeepsSecrets);
        Assert.Null(later.Get("a"));

        store.KeepsSecrets = true;
        store.KeepsSecrets = true;
        var again = new SiteCredentialStore(storage);
        Assert.True(again.KeepsSecrets);
        Assert.Equal("1", again.Get("a"));
        Assert.Equal("2", again.Get("b"));
    }

    [Fact(DisplayName = "Kept secrets that cannot be read are dropped, as on a first run")]
    public void UnreadableSecrets()
    {
        var storage = new MapStorage { [SiteCredentialStore.SecretsKey] = "not json" };
        var store = new SiteCredentialStore(storage);
        Assert.Null(store.Get("a"));
        Assert.False(string.IsNullOrEmpty(store.Description));
    }

    private sealed class MapStorage : Dictionary<string, string>, ISiteStorage
    {
        public string? Get(string key) => TryGetValue(key, out var value) ? value : null;

        public void Set(string key, string value) => this[key] = value;

        void ISiteStorage.Remove(string key) => Remove(key);
    }
}
