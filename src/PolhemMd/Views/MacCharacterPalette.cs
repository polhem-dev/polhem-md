using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace PolhemMd.Views;

/// <summary>
/// The macOS character palette, the emoji and symbols picker that the Edit menu of an AppKit app opens.
/// </summary>
[SupportedOSPlatform("macos")]
internal static partial class MacCharacterPalette
{
    private const string ObjectiveCLibrary = "/usr/lib/libobjc.A.dylib";

    /// <summary>
    /// Opens the palette, as AppKit's own Emoji &amp; Symbols item does. What is chosen there goes to the control that
    /// has the keyboard focus. Call it on the main thread, as a menu item's action runs.
    /// </summary>
    public static void Show()
    {
        var application = SendMessage(GetClass("NSApplication"), RegisterSelector("sharedApplication"));
        SendMessage(application, RegisterSelector("orderFrontCharacterPalette:"), IntPtr.Zero);
    }

    [LibraryImport(ObjectiveCLibrary, EntryPoint = "objc_getClass", StringMarshalling = StringMarshalling.Utf8)]
    private static partial IntPtr GetClass(string name);

    [LibraryImport(ObjectiveCLibrary, EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8)]
    private static partial IntPtr RegisterSelector(string name);

    [LibraryImport(ObjectiveCLibrary, EntryPoint = "objc_msgSend")]
    private static partial IntPtr SendMessage(IntPtr receiver, IntPtr selector);

    [LibraryImport(ObjectiveCLibrary, EntryPoint = "objc_msgSend")]
    private static partial IntPtr SendMessage(IntPtr receiver, IntPtr selector, IntPtr argument);
}
