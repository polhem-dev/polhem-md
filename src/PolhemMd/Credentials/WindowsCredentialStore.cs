using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace PolhemMd.Credentials;

/// <summary>Stores secrets as generic credentials in the Windows Credential Manager.</summary>
[SupportedOSPlatform("windows")]
internal sealed partial class WindowsCredentialStore(string service) : ICredentialStore
{
    private const string AdvApi = "advapi32.dll";
    private const uint CredTypeGeneric = 1;
    private const uint CredPersistLocalMachine = 2;
    private const int ErrorNotFound = 1168;

    public string Description => Localization.Loc.T(nameof(Localization.Strings.Store_CredentialManager));

    public bool IsPersistent => true;

    public string? Get(string account)
    {
        if (!CredRead(Target(account), CredTypeGeneric, 0, out var pointer))
        {
            var error = Marshal.GetLastPInvokeError();
            if (error == ErrorNotFound)
            {
                return null;
            }
            throw Failure("read", error);
        }
        try
        {
            var credential = Marshal.PtrToStructure<Credential>(pointer);
            var bytes = new byte[credential.CredentialBlobSize];
            Marshal.Copy(credential.CredentialBlob, bytes, 0, bytes.Length);
            return Encoding.UTF8.GetString(bytes);
        }
        finally
        {
            CredFree(pointer);
        }
    }

    public void Set(string account, string secret)
    {
        var bytes = Encoding.UTF8.GetBytes(secret);
        var target = Marshal.StringToCoTaskMemUni(Target(account));
        var userName = Marshal.StringToCoTaskMemUni(account);
        var blob = Marshal.AllocCoTaskMem(Math.Max(bytes.Length, 1));
        try
        {
            Marshal.Copy(bytes, 0, blob, bytes.Length);
            var credential = new Credential
            {
                Type = CredTypeGeneric,
                TargetName = target,
                UserName = userName,
                CredentialBlob = blob,
                CredentialBlobSize = (uint)bytes.Length,
                Persist = CredPersistLocalMachine,
            };
            if (!CredWrite(credential, 0))
            {
                throw Failure("write", Marshal.GetLastPInvokeError());
            }
        }
        finally
        {
            Marshal.FreeCoTaskMem(target);
            Marshal.FreeCoTaskMem(userName);
            Marshal.FreeCoTaskMem(blob);
        }
    }

    public void Remove(string account)
    {
        if (!CredDelete(Target(account), CredTypeGeneric, 0))
        {
            var error = Marshal.GetLastPInvokeError();
            if (error != ErrorNotFound)
            {
                throw Failure("remove", error);
            }
        }
    }

    private string Target(string account) => $"{service}/{account}";

    private static CredentialStoreException Failure(string operation, int error) =>
        new($"The Credential Manager could not {operation} the key (error {error}).");

    /// <summary>The Win32 CREDENTIALW structure, with its strings as pointers so it stays blittable.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Credential
    {
        public uint Flags;
        public uint Type;
        public IntPtr TargetName;
        public IntPtr Comment;
        public uint LastWrittenLow;
        public uint LastWrittenHigh;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public IntPtr TargetAlias;
        public IntPtr UserName;
    }

    [LibraryImport(AdvApi, EntryPoint = "CredReadW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CredRead(string target, uint type, uint flags, out IntPtr credential);

    [LibraryImport(AdvApi, EntryPoint = "CredWriteW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CredWrite(in Credential credential, uint flags);

    [LibraryImport(AdvApi, EntryPoint = "CredDeleteW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CredDelete(string target, uint type, uint flags);

    [LibraryImport(AdvApi)]
    private static partial void CredFree(IntPtr buffer);
}
