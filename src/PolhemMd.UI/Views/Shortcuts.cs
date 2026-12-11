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

    /// <summary>
    /// A shortcut as the platform writes it in text: the modifier symbols run together before the key on macOS
    /// (Cmd+Shift+J as ⇧⌘J), and the modifier names joined with + elsewhere (Ctrl+Shift+J).
    /// </summary>
    public static string Display(KeyGesture gesture, bool isMacOS)
    {
        var key = gesture.Key.ToString();
        var modifiers = gesture.KeyModifiers;
        if (isMacOS)
        {
            var symbols = (modifiers.HasFlag(KeyModifiers.Control) ? "⌃" : "") + (modifiers.HasFlag(KeyModifiers.Alt) ? "⌥" : "")
                + (modifiers.HasFlag(KeyModifiers.Shift) ? "⇧" : "") + (modifiers.HasFlag(KeyModifiers.Meta) ? "⌘" : "");
            return symbols + key;
        }
        var names = new List<string>();
        if (modifiers.HasFlag(KeyModifiers.Control))
        {
            names.Add("Ctrl");
        }
        if (modifiers.HasFlag(KeyModifiers.Alt))
        {
            names.Add("Alt");
        }
        if (modifiers.HasFlag(KeyModifiers.Shift))
        {
            names.Add("Shift");
        }
        names.Add(key);
        return string.Join("+", names);
    }

    /// <inheritdoc cref="Display(KeyGesture, bool)"/>
    public static string Display(KeyGesture gesture) => Display(gesture, OperatingSystem.IsMacOS());

    /// <summary>Replace, as the editor itself takes it: Option+Cmd+F on macOS, Ctrl+H on Windows and Linux.</summary>
    public static KeyGesture Replace =>
        OperatingSystem.IsMacOS() ? new(Key.F, KeyModifiers.Meta | KeyModifiers.Alt) : new(Key.H, KeyModifiers.Control);

    /// <summary>The keys that switch between reading and editing.</summary>
    public static KeyGesture ToggleMode { get; } = Command(Key.E);

    /// <summary>The keys that show or hide the AI chat.</summary>
    public static KeyGesture ToggleChat { get; } = Command(Key.J, shift: true);

    /// <summary>The keys that save the document.</summary>
    public static KeyGesture Save { get; } = Command(Key.S);

    /// <summary>The keys that show or hide the preview beside the editor in the tab shown.</summary>
    public static KeyGesture SplitPreview { get; } = new(Key.P, CommandModifier() | KeyModifiers.Alt);
}
