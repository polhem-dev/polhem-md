using Avalonia.Input;

namespace PolhemMd.Views;

/// <summary>Keyboard shortcuts with the platform's command key: ⌘ on macOS, Ctrl on Windows and Linux.</summary>
internal static class Shortcuts
{
    public static KeyModifiers CommandModifier(bool isMacOS) => isMacOS ? KeyModifiers.Meta : KeyModifiers.Control;

    public static KeyModifiers CommandModifier() => CommandModifier(OperatingSystem.IsMacOS());

    public static KeyGesture Command(Key key, bool shift = false) =>
        new(key, CommandModifier() | (shift ? KeyModifiers.Shift : KeyModifiers.None));

    /// <summary>Replace, as the editor itself takes it: Option+Cmd+F on macOS, Ctrl+H on Windows and Linux.</summary>
    public static KeyGesture Replace =>
        OperatingSystem.IsMacOS() ? new(Key.F, KeyModifiers.Meta | KeyModifiers.Alt) : new(Key.H, KeyModifiers.Control);
}
