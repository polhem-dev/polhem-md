using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace PolhemMd.Credentials;

/// <summary>
/// Stores secrets as generic passwords in the Keychain of macOS or iOS, through the Security framework, which both
/// systems have at the same path.
/// </summary>
[SupportedOSPlatform("macos")]
[SupportedOSPlatform("ios")]
internal sealed partial class KeychainCredentialStore(string service) : ICredentialStore
{
    private const string CoreFoundationLibrary = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string SecurityLibrary = "/System/Library/Frameworks/Security.framework/Security";

    private const int ErrSecSuccess = 0;
    private const int ErrSecDuplicateItem = -25299;
    private const int ErrSecItemNotFound = -25300;
    private const uint KCFStringEncodingUtf8 = 0x08000100;

    private static readonly Lazy<Symbols> s_symbols = new(Symbols.Load);

    public string Description => Localization.Loc.T(OperatingSystem.IsIOS() ? nameof(Localization.Strings.Store_KeychainIos) : nameof(Localization.Strings.Store_Keychain));

    public bool IsPersistent => true;

    public string? Get(string account)
    {
        var s = s_symbols.Value;
        using var query = new CFDictionaryBuilder(s);
        AddItemKeys(query, s, account);
        query.Add(s.SecReturnData, s.CFBooleanTrue);
        query.Add(s.SecMatchLimit, s.SecMatchLimitOne);

        var status = SecItemCopyMatching(query.Build(), out var data);
        if (status == ErrSecItemNotFound)
        {
            return null;
        }
        Check(status, "read");
        try
        {
            var length = checked((int)CFDataGetLength(data));
            var bytes = new byte[length];
            Marshal.Copy(CFDataGetBytePtr(data), bytes, 0, length);
            return Encoding.UTF8.GetString(bytes);
        }
        finally
        {
            CFRelease(data);
        }
    }

    public void Set(string account, string secret)
    {
        var s = s_symbols.Value;
        var bytes = Encoding.UTF8.GetBytes(secret);
        var data = CFDataCreate(IntPtr.Zero, bytes, bytes.Length);
        try
        {
            using var item = new CFDictionaryBuilder(s);
            AddItemKeys(item, s, account);
            item.AddString(s.SecAttrLabel, $"{service} ({account})");
            item.Add(s.SecValueData, data);
            var status = SecItemAdd(item.Build(), IntPtr.Zero);
            if (status == ErrSecDuplicateItem)
            {
                using var query = new CFDictionaryBuilder(s);
                AddItemKeys(query, s, account);
                using var update = new CFDictionaryBuilder(s);
                update.Add(s.SecValueData, data);
                status = SecItemUpdate(query.Build(), update.Build());
            }
            Check(status, "write");
        }
        finally
        {
            CFRelease(data);
        }
    }

    public void Remove(string account)
    {
        var s = s_symbols.Value;
        using var query = new CFDictionaryBuilder(s);
        AddItemKeys(query, s, account);
        var status = SecItemDelete(query.Build());
        if (status != ErrSecItemNotFound)
        {
            Check(status, "remove");
        }
    }

    private void AddItemKeys(CFDictionaryBuilder dictionary, Symbols s, string account)
    {
        dictionary.Add(s.SecClass, s.SecClassGenericPassword);
        dictionary.AddString(s.SecAttrService, service);
        dictionary.AddString(s.SecAttrAccount, account);
    }

    private static void Check(int status, string operation)
    {
        if (status != ErrSecSuccess)
        {
            throw new CredentialStoreException($"The Keychain could not {operation} the key (OSStatus {status}).");
        }
    }

    /// <summary>The framework constants the Keychain queries use, read from the libraries' exported symbols.</summary>
    private sealed class Symbols
    {
        public required IntPtr SecClass { get; init; }
        public required IntPtr SecClassGenericPassword { get; init; }
        public required IntPtr SecAttrService { get; init; }
        public required IntPtr SecAttrAccount { get; init; }
        public required IntPtr SecAttrLabel { get; init; }
        public required IntPtr SecValueData { get; init; }
        public required IntPtr SecReturnData { get; init; }
        public required IntPtr SecMatchLimit { get; init; }
        public required IntPtr SecMatchLimitOne { get; init; }
        public required IntPtr CFBooleanTrue { get; init; }
        public required IntPtr KeyCallBacks { get; init; }
        public required IntPtr ValueCallBacks { get; init; }

        public static Symbols Load()
        {
            var security = NativeLibrary.Load(SecurityLibrary);
            var coreFoundation = NativeLibrary.Load(CoreFoundationLibrary);

            // Each constant is a global variable holding a CFTypeRef, so the export is read for the value it points to.
            static IntPtr Constant(IntPtr library, string name) => Marshal.ReadIntPtr(NativeLibrary.GetExport(library, name));

            return new Symbols
            {
                SecClass = Constant(security, "kSecClass"),
                SecClassGenericPassword = Constant(security, "kSecClassGenericPassword"),
                SecAttrService = Constant(security, "kSecAttrService"),
                SecAttrAccount = Constant(security, "kSecAttrAccount"),
                SecAttrLabel = Constant(security, "kSecAttrLabel"),
                SecValueData = Constant(security, "kSecValueData"),
                SecReturnData = Constant(security, "kSecReturnData"),
                SecMatchLimit = Constant(security, "kSecMatchLimit"),
                SecMatchLimitOne = Constant(security, "kSecMatchLimitOne"),
                CFBooleanTrue = Constant(coreFoundation, "kCFBooleanTrue"),
                // The callback tables are structures, passed by their address.
                KeyCallBacks = NativeLibrary.GetExport(coreFoundation, "kCFTypeDictionaryKeyCallBacks"),
                ValueCallBacks = NativeLibrary.GetExport(coreFoundation, "kCFTypeDictionaryValueCallBacks"),
            };
        }
    }

    /// <summary>Collects keys and values, builds a CFDictionary of them, and releases what it created.</summary>
    private sealed class CFDictionaryBuilder(Symbols symbols) : IDisposable
    {
        private readonly List<IntPtr> _keys = [];
        private readonly List<IntPtr> _values = [];
        private readonly List<IntPtr> _owned = [];

        public void Add(IntPtr key, IntPtr value)
        {
            _keys.Add(key);
            _values.Add(value);
        }

        public void AddString(IntPtr key, string value)
        {
            var bytes = Encoding.UTF8.GetBytes(value + "\0");
            var cfString = CFStringCreateWithCString(IntPtr.Zero, bytes, KCFStringEncodingUtf8);
            _owned.Add(cfString);
            Add(key, cfString);
        }

        public IntPtr Build()
        {
            var dictionary = CFDictionaryCreate(
                IntPtr.Zero, [.. _keys], [.. _values], _keys.Count, symbols.KeyCallBacks, symbols.ValueCallBacks);
            _owned.Add(dictionary);
            return dictionary;
        }

        public void Dispose()
        {
            foreach (var item in _owned)
            {
                CFRelease(item);
            }
            _owned.Clear();
        }
    }

    [LibraryImport(CoreFoundationLibrary)]
    private static partial IntPtr CFStringCreateWithCString(IntPtr allocator, [In] byte[] cString, uint encoding);

    [LibraryImport(CoreFoundationLibrary)]
    private static partial IntPtr CFDataCreate(IntPtr allocator, [In] byte[] bytes, nint length);

    [LibraryImport(CoreFoundationLibrary)]
    private static partial nint CFDataGetLength(IntPtr data);

    [LibraryImport(CoreFoundationLibrary)]
    private static partial IntPtr CFDataGetBytePtr(IntPtr data);

    [LibraryImport(CoreFoundationLibrary)]
    private static partial IntPtr CFDictionaryCreate(
        IntPtr allocator, [In] IntPtr[] keys, [In] IntPtr[] values, nint count, IntPtr keyCallBacks, IntPtr valueCallBacks);

    [LibraryImport(CoreFoundationLibrary)]
    private static partial void CFRelease(IntPtr cf);

    [LibraryImport(SecurityLibrary)]
    private static partial int SecItemAdd(IntPtr attributes, IntPtr result);

    [LibraryImport(SecurityLibrary)]
    private static partial int SecItemCopyMatching(IntPtr query, out IntPtr result);

    [LibraryImport(SecurityLibrary)]
    private static partial int SecItemUpdate(IntPtr query, IntPtr attributesToUpdate);

    [LibraryImport(SecurityLibrary)]
    private static partial int SecItemDelete(IntPtr query);
}
