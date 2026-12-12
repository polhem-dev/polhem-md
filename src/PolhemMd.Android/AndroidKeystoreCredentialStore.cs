using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Android.Security.Keystore;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;
using PolhemMd.Credentials;

namespace PolhemMd;

/// <summary>
/// Keeps secrets in a file in the app's private storage, each one encrypted with AES-GCM under a key that lives in the
/// Android Keystore and never leaves it.
/// </summary>
/// <remarks>
/// The account name is bound to its ciphertext as associated data, so an entry copied under another account does not
/// decrypt. A secret that no longer decrypts, because the key was lost or the file was changed, reads as no secret,
/// and the next <see cref="Set"/> replaces it.
/// </remarks>
[SupportedOSPlatform("android23.0")]
internal sealed class AndroidKeystoreCredentialStore(string path) : ICredentialStore
{
    private const string KeystoreProvider = "AndroidKeyStore";
    private const string KeyAlias = "dev.polhem.md.credentials";
    private const string Transformation = "AES/GCM/NoPadding";
    private const int TagBits = 128;
    private const int IvBytes = 12;

    private readonly Lock _lock = new();

    public string Description => Localization.Loc.T(nameof(Localization.Strings.Store_AndroidKeystore));

    public bool IsPersistent => true;

    public string? Get(string account)
    {
        lock (_lock)
        {
            if (!Read().TryGetValue(account, out var sealedSecret))
            {
                return null;
            }
            try
            {
                return Open(account, sealedSecret);
            }
            catch (FormatException)
            {
                return null;
            }
            catch (GeneralSecurityException)
            {
                // A key that was removed or invalidated, or an entry that was changed, leaves nothing to read.
                return null;
            }
        }
    }

    public void Set(string account, string secret)
    {
        lock (_lock)
        {
            var entries = Read();
            try
            {
                entries[account] = Seal(account, secret);
            }
            catch (GeneralSecurityException ex)
            {
                throw new CredentialStoreException($"The Android Keystore could not encrypt the secret: {ex.GetType().Name}.");
            }
            Write(entries);
        }
    }

    public void Remove(string account)
    {
        lock (_lock)
        {
            var entries = Read();
            if (entries.Remove(account))
            {
                Write(entries);
            }
        }
    }

    private static string Seal(string account, string secret)
    {
        using var cipher = Cipher.GetInstance(Transformation)!;
        cipher.Init(CipherMode.EncryptMode, GetOrCreateKey());
        cipher.UpdateAAD(Encoding.UTF8.GetBytes(account));
        var sealedBytes = cipher.DoFinal(Encoding.UTF8.GetBytes(secret))!;
        var iv = cipher.GetIV()!;
        if (iv.Length != IvBytes)
        {
            throw new CredentialStoreException($"The Android Keystore chose a {iv.Length}-byte nonce, where {IvBytes} bytes were expected.");
        }
        var result = new byte[1 + iv.Length + sealedBytes.Length];
        result[0] = IvBytes;
        iv.CopyTo(result, 1);
        sealedBytes.CopyTo(result, 1 + iv.Length);
        return Convert.ToBase64String(result);
    }

    private static string? Open(string account, string sealedSecret)
    {
        var key = GetKey();
        if (key is null)
        {
            return null;
        }
        var bytes = Convert.FromBase64String(sealedSecret);
        // The Keystore's GCM nonces are 12 bytes; anything else, or too few bytes for the tag, was not written here.
        if (bytes.Length < 1 + IvBytes + (TagBits / 8) || bytes[0] != IvBytes)
        {
            return null;
        }
        using var cipher = Cipher.GetInstance(Transformation)!;
        using var spec = new GCMParameterSpec(TagBits, bytes, 1, IvBytes);
        cipher.Init(CipherMode.DecryptMode, key, spec);
        cipher.UpdateAAD(Encoding.UTF8.GetBytes(account));
        var plain = cipher.DoFinal(bytes, 1 + IvBytes, bytes.Length - 1 - IvBytes)!;
        return Encoding.UTF8.GetString(plain);
    }

    private static IKey? GetKey()
    {
        using var keystore = KeyStore.GetInstance(KeystoreProvider)!;
        keystore.Load(null);
        return keystore.GetKey(KeyAlias, null);
    }

    private static IKey GetOrCreateKey()
    {
        if (GetKey() is { } key)
        {
            return key;
        }
        using var generator = KeyGenerator.GetInstance(KeyProperties.KeyAlgorithmAes, KeystoreProvider)!;
        using var spec = new KeyGenParameterSpec.Builder(KeyAlias, KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt)
            .SetBlockModes(KeyProperties.BlockModeGcm)!
            .SetEncryptionPaddings(KeyProperties.EncryptionPaddingNone)!
            .SetKeySize(256)!
            .Build();
        generator.Init(spec);
        return generator.GenerateKey()!;
    }

    private Dictionary<string, string> Read()
    {
        try
        {
            if (!File.Exists(path))
            {
                return new(StringComparer.Ordinal);
            }
            using var stream = File.OpenRead(path);
            var entries = JsonSerializer.Deserialize(stream, CredentialFileContext.Default.DictionaryStringString);
            return entries is null ? new(StringComparer.Ordinal) : new(entries, StringComparer.Ordinal);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new CredentialStoreException($"The credential file could not be read: {ex.GetType().Name}.");
        }
        catch (JsonException)
        {
            // A file that is not ours to read holds no secret the store can open; the next write replaces it.
            return new(StringComparer.Ordinal);
        }
    }

    private void Write(Dictionary<string, string> entries)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temporary = path + ".tmp";
            using (var stream = File.Create(temporary))
            {
                JsonSerializer.Serialize(stream, entries, CredentialFileContext.Default.DictionaryStringString);
            }
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new CredentialStoreException($"The credential file could not be written: {ex.GetType().Name}.");
        }
    }
}

[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class CredentialFileContext : JsonSerializerContext;
