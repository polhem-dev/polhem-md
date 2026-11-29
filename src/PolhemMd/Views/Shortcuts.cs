using Avalonia.Controls;
using Avalonia.Input;

namespace PolhemMd.Views;

/// <summary>Keyboard shortcuts with the platform's command key: ⌘ on macOS, Ctrl on Windows and Linux.</summary>
internal static class Shortcuts
{
    public static KeyModifiers CommandModifier(bool isMacOS) => isMacOS ? KeyModifiers.Meta : KeyModifiers.Control;

    public static KeyModifiers CommandModifier() => CommandModifier(OperatingSystem.IsMacOS());

    public static KeyGesture Command(Key key, bool shift = false) =>
        new(key, CommandModifier() | (shift ? KeyModifiers.Shift : KeyModifiers.None));

    /// <summary>
    /// Lets a window without a menu bar of its own close with Cmd+W (Ctrl+W), and with Escape when asked. On macOS
    /// the menu bar shows only the application menu while such a window is in front, so no Close Window item takes
    /// the shortcut for it.
    /// </summary>
    public static void BindClose(Window window, bool escape = false)
    {
        var close = new RelayCommand(window.Close);
        window.KeyBindings.Add(new KeyBinding { Gesture = Command(Key.W), Command = close });
        if (escape)
        {
            window.KeyBindings.Add(new KeyBinding { Gesture = new KeyGesture(Key.Escape), Command = close });
        }
    }

    /// <summary>Replace, as the editor itself takes it: Option+Cmd+F on macOS, Ctrl+H on Windows and Linux.</summary>
    public static KeyGesture Replace =>
        OperatingSystem.IsMacOS() ? new(Key.F, KeyModifiers.Meta | KeyModifiers.Alt) : new(Key.H, KeyModifiers.Control);
}
