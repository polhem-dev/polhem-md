namespace PolhemMd.Credentials;

/// <summary>Short texts kept by name for later runs, such as a browser's local storage.</summary>
internal interface ISiteStorage
{
    /// <summary>The text kept under <paramref name="key"/>, or <see langword="null"/> when there is none.</summary>
    string? Get(string key);

    void Set(string key, string value);

    void Remove(string key);
}
