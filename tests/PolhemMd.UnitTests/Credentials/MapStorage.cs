using PolhemMd.Credentials;

namespace PolhemMd.UnitTests.Credentials;

/// <summary>A browser's site storage, in memory.</summary>
internal sealed class MapStorage : Dictionary<string, string>, ISiteStorage
{
    public string? Get(string key) => TryGetValue(key, out var value) ? value : null;

    public void Set(string key, string value) => this[key] = value;

    void ISiteStorage.Remove(string key) => Remove(key);
}
