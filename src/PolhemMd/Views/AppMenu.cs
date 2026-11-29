using Avalonia.Controls;
using Avalonia.Input;
using PolhemMd.Settings;

namespace PolhemMd.Views;

/// <summary>
/// The menus. On macOS they go to the system menu bar, which also handles their shortcuts; on Windows and Linux the
/// window shows them in a menu bar and binds the same shortcuts itself.
/// </summary>
internal static class AppMenu
{
    /// <summary>The application menu that macOS shows under the app's name.</summary>
    public static NativeMenu CreateApplicationMenu(Workspace workspace) =>
    [
        Item("About Polhem MD", () => AboutWindow.Show(null)),
        new NativeMenuItemSeparator(),
        Item("Settings…", () => workspace.ShowSettings(null), Shortcuts.Command(Key.OemComma)),
    ];

    /// <summary>The menu bar of a document window.</summary>
    public static NativeMenu CreateWindowMenu(DocumentWindow window, Workspace workspace)
    {
        var file = new NativeMenu
        {
            Item("New", () => workspace.NewWindow(), Shortcuts.Command(Key.N)),
            Item("Open…", () => _ = window.OpenAsync(), Shortcuts.Command(Key.O)),
            Item("Open Folder…", () => _ = window.OpenFolderAsync(), Shortcuts.Command(Key.O, shift: true)),
            new NativeMenuItemSeparator(),
            Item("Save", () => _ = window.SaveAsync(), Shortcuts.Command(Key.S)),
            Item("Save As…", () => _ = window.SaveAsAsync(), Shortcuts.Command(Key.S, shift: true)),
            new NativeMenuItemSeparator(),
            Item("Close Window", window.Close, Shortcuts.Command(Key.W)),
        };
        if (!OperatingSystem.IsMacOS())
        {
            file.Add(new NativeMenuItemSeparator());
            file.Add(Item("Settings…", () => workspace.ShowSettings(window), Shortcuts.Command(Key.OemComma)));
        }

        var view = new NativeMenu
        {
            Item("Editor Only", () => window.SetViewMode(ViewMode.EditorOnly), Shortcuts.Command(Key.D1)),
            Item("Editor and Preview", () => window.SetViewMode(ViewMode.Split), Shortcuts.Command(Key.D2)),
            Item("Preview Only", () => window.SetViewMode(ViewMode.PreviewOnly), Shortcuts.Command(Key.D3)),
            new NativeMenuItemSeparator(),
            Item("Toggle Sidebar", window.ToggleSidebar, Shortcuts.Command(Key.L, shift: true)),
            Item("Toggle Formatting Bar", window.ToggleFormattingBar),
        };

        var ai = new NativeMenu
        {
            Item("Edit with AI…", window.EditWithAi, Shortcuts.Command(Key.J)),
            Item("Toggle AI Chat", window.ToggleChat, Shortcuts.Command(Key.J, shift: true)),
        };

        var menu = new NativeMenu
        {
            new NativeMenuItem("File") { Menu = file },
            new NativeMenuItem("View") { Menu = view },
            new NativeMenuItem("AI") { Menu = ai },
        };
        if (!OperatingSystem.IsMacOS())
        {
            menu.Add(new NativeMenuItem("Help") { Menu = [Item("About Polhem MD", () => AboutWindow.Show(window))] });
        }
        return menu;
    }

    /// <summary>
    /// Binds every shortcut of the menu to the window, for Windows and Linux, where the menu bar in the window shows
    /// the shortcuts but does not handle them.
    /// </summary>
    public static void BindShortcuts(Window window, NativeMenu menu)
    {
        foreach (var item in menu.Items.OfType<NativeMenuItem>())
        {
            if (item.Menu is { } submenu)
            {
                BindShortcuts(window, submenu);
            }
            else if (item.Gesture is { } gesture)
            {
                var target = item;
                window.KeyBindings.Add(new KeyBinding { Gesture = gesture, Command = new RelayCommand(() => target.Command?.Execute(null)) });
            }
        }
    }

    private static NativeMenuItem Item(string header, Action action, KeyGesture? gesture = null) =>
        new(header) { Gesture = gesture, Command = new RelayCommand(action) };
}
