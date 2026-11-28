using PolhemMd.Credentials;

namespace PolhemMd.UnitTests.Credentials;

public sealed class CredentialStoreTests
{
    /// <summary>
    /// Set to 1 to run the round trip against the real store of the operating system. It is off by default, because a
    /// CI runner may have no unlocked keychain or keyring and the test would then measure the runner, not the code.
    /// </summary>
    private const string SystemStoreVariable = "POLHEM_MD_TEST_SYSTEM_CREDENTIALS";

    [Fact(DisplayName = "The in-memory store keeps, replaces and removes secrets, and says it does not persist")]
    public void InMemoryRoundTrip() => RoundTrip(new InMemoryCredentialStore(), expectPersistent: false);

    [Fact(DisplayName = "The system's credential store keeps, replaces and removes a secret")]
    public void SystemRoundTrip()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable(SystemStoreVariable) == "1", $"Set {SystemStoreVariable}=1 to run.");

        var store = CredentialStores.CreateForCurrentPlatform();
        Assert.SkipWhen(store is InMemoryCredentialStore, "This system has no credential store.");
        RoundTrip(store, expectPersistent: true);
    }

    [Fact(DisplayName = "The credential store for the current platform is created without error")]
    public void CreatesStore()
    {
        var store = CredentialStores.CreateForCurrentPlatform();

        Assert.False(string.IsNullOrWhiteSpace(store.Description));
        Assert.Equal(!(store is InMemoryCredentialStore), store.IsPersistent);
    }

    private static void RoundTrip(ICredentialStore store, bool expectPersistent)
    {
        var account = $"test:{Guid.NewGuid():N}";
        try
        {
            Assert.Equal(expectPersistent, store.IsPersistent);
            Assert.Null(store.Get(account));

            store.Set(account, "sk-first 鍵");
            Assert.Equal("sk-first 鍵", store.Get(account));

            store.Set(account, "sk-second");
            Assert.Equal("sk-second", store.Get(account));

            store.Remove(account);
            Assert.Null(store.Get(account));
            store.Remove(account);
        }
        finally
        {
            store.Remove(account);
        }
    }
}
