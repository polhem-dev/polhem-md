using Avalonia.Controls;
using Avalonia.Input;

namespace PolhemMd.Views;

/// <summary>Keyboard shortcuts with the platform's command key: ⌘ on macOS, Ctrl on Windows and Linux.</summary>
internal static class Shortcuts
{
    /// <summary>
    /// Whether the keyboard is a Mac's, which takes ⌘ for commands. The app on macOS is; the web app sets it from the
    /// browser's platform before it starts, so a page on a Mac takes ⌘ too (polhem-dev/polhem-md#311).
    /// </summary>
    public static bool IsMac { get; set; } = OperatingSystem.IsMacOS();

    public static KeyModifiers CommandModifier(bool isMacOS) => isMacOS ? KeyModifiers.Meta : KeyModifiers.Control;

    public static KeyModifiers CommandModifier() => CommandModifier(IsMac);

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
        var key = KeyName(gesture.Key);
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
    public static string Display(KeyGesture gesture) => Display(gesture, IsMac);

    // The character on the key where Avalonia's name is not what the key shows (OemComma, D0), as menus write it.
    private static string KeyName(Key key) => key switch
    {
        >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(),
        >= Key.NumPad0 and <= Key.NumPad9 => ((char)('0' + (key - Key.NumPad0))).ToString(),
        Key.OemComma => ",",
        Key.OemPeriod => ".",
        Key.OemMinus => "-",
        Key.OemOpenBrackets => "[",
        Key.OemCloseBrackets => "]",
        Key.OemSemicolon => ";",
        Key.OemQuotes => "'",
        Key.OemQuestion => "/",
        Key.OemPipe => "\\",
        Key.OemTilde => "`",
        Key.Escape => "Esc",
        Key.Right => "→",
        Key.Left => "←",
        _ => key.ToString(),
    };

    /// <summary>Replace, as the editor itself takes it: Option+Cmd+F on macOS, Ctrl+H on Windows and Linux.</summary>
    public static KeyGesture Replace =>
        IsMac ? new(Key.F, KeyModifiers.Meta | KeyModifiers.Alt) : new(Key.H, KeyModifiers.Control);

    /// <summary>The keys that switch between reading and editing.</summary>
    public static KeyGesture ToggleMode => Command(Key.E);

    /// <summary>The keys that show or hide the AI chat.</summary>
    public static KeyGesture ToggleChat => Command(Key.J, shift: true);

    /// <summary>The keys that save the document.</summary>
    public static KeyGesture Save => Command(Key.S);

    /// <summary>
    /// The keys that expand the editor's selection, as the editor itself takes them: Ctrl+Shift+Cmd+Right on macOS, where
    /// Shift+Option+Right selects by word, and Shift+Alt+Right on Windows and Linux.
    /// </summary>
    public static KeyGesture ExpandSelection => SelectionScope(Key.Right);

    /// <summary>The keys that shrink the editor's selection back: as <see cref="ExpandSelection"/>, with Left.</summary>
    public static KeyGesture ShrinkSelection => SelectionScope(Key.Left);

    private static KeyGesture SelectionScope(Key key) =>
        new(key, IsMac ? KeyModifiers.Control | KeyModifiers.Shift | KeyModifiers.Meta : KeyModifiers.Shift | KeyModifiers.Alt);

    /// <summary>The keys that show or hide the preview beside the editor in the tab shown.</summary>
    public static KeyGesture SplitPreview => new(Key.P, CommandModifier() | KeyModifiers.Alt);
}
