using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace PolhemMd.Credentials;

/// <summary>
/// Stores secrets through the freedesktop Secret Service (GNOME Keyring, KWallet), with libsecret.
/// </summary>
/// <remarks>
/// The non-variadic <c>secret_password_*v_sync</c> functions are used, because a variadic native call cannot be made
/// reliably from .NET on every architecture. The schema structure is laid out by hand for the same reason.
/// </remarks>
[SupportedOSPlatform("linux")]
internal sealed partial class LinuxSecretServiceCredentialStore : ICredentialStore, IDisposable
{
    private const string SecretLibrary = "libsecret-1.so.0";
    private const string GLibLibrary = "libglib-2.0.so.0";

    private const string ServiceAttribute = "service";
    private const string AccountAttribute = "account";

    // SecretSchema: a name pointer, an int of flags, 32 attributes of a name pointer and an int type each, then an int
    // and seven reserved pointers. On a 64-bit system every int is padded to eight bytes by the pointer after it.
    private const int SchemaSize = 8 + 8 + (32 * 16) + 8 + (7 * 8);

    private readonly string _service;
    private readonly IntPtr _schema;
    private readonly IntPtr _schemaName;
    private readonly IntPtr _serviceAttributeName;
    private readonly IntPtr _accountAttributeName;

    private LinuxSecretServiceCredentialStore(string service)
    {
        _service = service;
        _schemaName = Marshal.StringToCoTaskMemUTF8("dev.polhem.md.ApiKey");
        _serviceAttributeName = Marshal.StringToCoTaskMemUTF8(ServiceAttribute);
        _accountAttributeName = Marshal.StringToCoTaskMemUTF8(AccountAttribute);
        _schema = Marshal.AllocCoTaskMem(SchemaSize);
        Marshal.Copy(new byte[SchemaSize], 0, _schema, SchemaSize);
        Marshal.WriteIntPtr(_schema, 0, _schemaName);
        // Attributes start after the name and the flags (0, SECRET_SCHEMA_NONE); type 0 is SECRET_SCHEMA_ATTRIBUTE_STRING.
        Marshal.WriteIntPtr(_schema, 16, _serviceAttributeName);
        Marshal.WriteIntPtr(_schema, 32, _accountAttributeName);
    }

    public string Description => Localization.Loc.T(nameof(Localization.Strings.Store_SecretService));

    public bool IsPersistent => true;

    /// <summary>
    /// Connects to the Secret Service, or returns <see langword="null"/> when libsecret is not installed or no keyring
    /// service answers, as on a server or a minimal desktop.
    /// </summary>
    public static LinuxSecretServiceCredentialStore? TryCreate(string service)
    {
        if (!Environment.Is64BitProcess)
        {
            return null;
        }
        LinuxSecretServiceCredentialStore? store = null;
        try
        {
            store = new LinuxSecretServiceCredentialStore(service);
            // A lookup that fails, rather than finding nothing, means no keyring service is reachable.
            store.Get("probe");
            return store;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or CredentialStoreException)
        {
            store?.Dispose();
            return null;
        }
    }

    public string? Get(string account)
    {
        using var attributes = new Attributes(_service, account);
        IntPtr error = IntPtr.Zero;
        var password = secret_password_lookupv_sync(_schema, attributes.Table, IntPtr.Zero, ref error);
        ThrowOnError(error, "read");
        if (password == IntPtr.Zero)
        {
            return null;
        }
        try
        {
            return Marshal.PtrToStringUTF8(password);
        }
        finally
        {
            secret_password_free(password);
        }
    }

    public void Set(string account, string secret)
    {
        using var attributes = new Attributes(_service, account);
        IntPtr error = IntPtr.Zero;
        secret_password_storev_sync(
            _schema, attributes.Table, null, $"{_service} ({account})", secret, IntPtr.Zero, ref error);
        ThrowOnError(error, "write");
    }

    public void Remove(string account)
    {
        using var attributes = new Attributes(_service, account);
        IntPtr error = IntPtr.Zero;
        secret_password_clearv_sync(_schema, attributes.Table, IntPtr.Zero, ref error);
        ThrowOnError(error, "remove");
    }

    public void Dispose()
    {
        Marshal.FreeCoTaskMem(_schema);
        Marshal.FreeCoTaskMem(_schemaName);
        Marshal.FreeCoTaskMem(_serviceAttributeName);
        Marshal.FreeCoTaskMem(_accountAttributeName);
    }

    private static void ThrowOnError(IntPtr error, string operation)
    {
        if (error == IntPtr.Zero)
        {
            return;
        }
        // GError: a 32-bit domain, a 32-bit code, then the message pointer.
        var message = Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(error, 8));
        g_error_free(error);
        throw new CredentialStoreException($"The keyring could not {operation} the key: {message}");
    }

    /// <summary>A GHashTable of the attributes that identify one secret, with the strings it points to.</summary>
    private readonly struct Attributes : IDisposable
    {
        private readonly IntPtr[] _strings;

        public Attributes(string service, string account)
        {
            var glib = NativeLibrary.Load(GLibLibrary);
            Table = g_hash_table_new(NativeLibrary.GetExport(glib, "g_str_hash"), NativeLibrary.GetExport(glib, "g_str_equal"));
            _strings =
            [
                Marshal.StringToCoTaskMemUTF8(ServiceAttribute), Marshal.StringToCoTaskMemUTF8(service),
                Marshal.StringToCoTaskMemUTF8(AccountAttribute), Marshal.StringToCoTaskMemUTF8(account),
            ];
            g_hash_table_insert(Table, _strings[0], _strings[1]);
            g_hash_table_insert(Table, _strings[2], _strings[3]);
        }

        public IntPtr Table { get; }

        public void Dispose()
        {
            // The table was made without free functions, so it does not own the strings.
            g_hash_table_unref(Table);
            foreach (var pointer in _strings)
            {
                Marshal.FreeCoTaskMem(pointer);
            }
        }
    }

    [LibraryImport(SecretLibrary, StringMarshalling = StringMarshalling.Utf8)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool secret_password_storev_sync(
        IntPtr schema, IntPtr attributes, string? collection, string label, string password, IntPtr cancellable, ref IntPtr error);

    [LibraryImport(SecretLibrary)]
    private static partial IntPtr secret_password_lookupv_sync(IntPtr schema, IntPtr attributes, IntPtr cancellable, ref IntPtr error);

    [LibraryImport(SecretLibrary)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool secret_password_clearv_sync(IntPtr schema, IntPtr attributes, IntPtr cancellable, ref IntPtr error);

    [LibraryImport(SecretLibrary)]
    private static partial void secret_password_free(IntPtr password);

    [LibraryImport(GLibLibrary)]
    private static partial IntPtr g_hash_table_new(IntPtr hashFunction, IntPtr equalFunction);

    [LibraryImport(GLibLibrary)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool g_hash_table_insert(IntPtr table, IntPtr key, IntPtr value);

    [LibraryImport(GLibLibrary)]
    private static partial void g_hash_table_unref(IntPtr table);

    [LibraryImport(GLibLibrary)]
    private static partial void g_error_free(IntPtr error);
}
