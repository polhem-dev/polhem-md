using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace PolhemMd.Associations;

/// <summary>
/// Makes the app bundle the default for Markdown files through Launch Services, which lets an app set the default
/// handler of a content type itself.
/// </summary>
[SupportedOSPlatform("macos")]
internal sealed partial class MacDefaultApp(string bundleIdentifier) : IDefaultAppRegistration
{
    /// <summary>The type macOS gives <c>.md</c> and <c>.markdown</c> files, which <c>Info.plist</c> claims.</summary>
    internal const string MarkdownType = "net.daringfireball.markdown";

    private const string CoreFoundationLibrary = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string CoreServicesLibrary = "/System/Library/Frameworks/CoreServices.framework/CoreServices";
    private const uint AllRoles = 0xFFFFFFFF;

    public Uri? SystemSettingsPage => null;

    /// <summary>The registration of the running app bundle, or <see langword="null"/> when the app runs outside one.</summary>
    public static MacDefaultApp? ForMainBundle()
    {
        var identifier = BundleIdentifier(CFBundleGetMainBundle());
        return identifier is null ? null : new MacDefaultApp(identifier);
    }

    public bool IsDefault()
    {
        using var type = new CFString(MarkdownType);
        var application = LSCopyDefaultApplicationURLForContentType(type.Handle, AllRoles, out var error);
        ReleaseIfSet(error);
        if (application == IntPtr.Zero)
        {
            return false;
        }
        try
        {
            var bundle = CFBundleCreate(IntPtr.Zero, application);
            try
            {
                return string.Equals(BundleIdentifier(bundle), bundleIdentifier, StringComparison.OrdinalIgnoreCase);
            }
            finally
            {
                ReleaseIfSet(bundle);
            }
        }
        finally
        {
            CFRelease(application);
        }
    }

    public DefaultAppResult MakeDefault()
    {
        using var type = new CFString(MarkdownType);
        using var handler = new CFString(bundleIdentifier);
        // NOTE: Apple marks this call deprecated since macOS 12 in favor of NSWorkspace, which needs an Objective-C
        // block to call from .NET. It still works, but only asks: the change waits for the user to confirm it in a
        // dialog that Finder shows, and success here means the question was put.
        var status = LSSetDefaultRoleHandlerForContentType(type.Handle, AllRoles, handler.Handle);
        if (status != 0)
        {
            return DefaultAppResult.Failed;
        }
        return IsDefault() ? DefaultAppResult.Default : DefaultAppResult.ConfirmInSystemDialog;
    }

    /// <summary>Launch Services follows the bundle wherever it moves, so there is nothing to point again.</summary>
    public void Refresh()
    {
        // Nothing to do: see the summary.
    }

    private static string? BundleIdentifier(IntPtr bundle)
    {
        if (bundle == IntPtr.Zero)
        {
            return null;
        }
        // CFBundleGetIdentifier follows the get rule: the string belongs to the bundle and is not released here.
        var identifier = CFBundleGetIdentifier(bundle);
        if (identifier == IntPtr.Zero)
        {
            return null;
        }
        var length = CFStringGetLength(identifier);
        var chars = new char[length];
        unsafe
        {
            fixed (char* buffer = chars)
            {
                CFStringGetCharacters(identifier, new CFRange(0, length), buffer);
            }
        }
        return new string(chars);
    }

    private static void ReleaseIfSet(IntPtr cf)
    {
        if (cf != IntPtr.Zero)
        {
            CFRelease(cf);
        }
    }

    /// <summary>A Core Foundation string made from a .NET one, released when disposed.</summary>
    private sealed class CFString : IDisposable
    {
        public CFString(string text) => Handle = CFStringCreateWithCharacters(IntPtr.Zero, text, text.Length);

        public IntPtr Handle { get; }

        public void Dispose() => ReleaseIfSet(Handle);
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct CFRange(nint location, nint length)
    {
        public readonly nint Location = location;
        public readonly nint Length = length;
    }

    [LibraryImport(CoreFoundationLibrary, StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr CFStringCreateWithCharacters(IntPtr allocator, string chars, nint length);

    [LibraryImport(CoreFoundationLibrary)]
    private static partial nint CFStringGetLength(IntPtr text);

    [LibraryImport(CoreFoundationLibrary)]
    private static unsafe partial void CFStringGetCharacters(IntPtr text, CFRange range, char* buffer);

    [LibraryImport(CoreFoundationLibrary)]
    private static partial IntPtr CFBundleGetMainBundle();

    [LibraryImport(CoreFoundationLibrary)]
    private static partial IntPtr CFBundleCreate(IntPtr allocator, IntPtr url);

    [LibraryImport(CoreFoundationLibrary)]
    private static partial IntPtr CFBundleGetIdentifier(IntPtr bundle);

    [LibraryImport(CoreFoundationLibrary)]
    private static partial void CFRelease(IntPtr cf);

    [LibraryImport(CoreServicesLibrary)]
    private static partial IntPtr LSCopyDefaultApplicationURLForContentType(IntPtr contentType, uint role, out IntPtr error);

    [LibraryImport(CoreServicesLibrary)]
    private static partial int LSSetDefaultRoleHandlerForContentType(IntPtr contentType, uint role, IntPtr handlerBundleIdentifier);
}
