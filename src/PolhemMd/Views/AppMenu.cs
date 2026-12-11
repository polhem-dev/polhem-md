using System.Collections.Specialized;
using Avalonia.Controls;
using Avalonia.Input;
using PolhemMd.Localization;
using PolhemMd.Settings;

namespace PolhemMd.Views;

/// <summary>
/// The menus. On macOS they go to the system menu bar, which also handles their shortcuts; on Windows and Linux the
/// window shows them in a menu bar and binds the same shortcuts itself.
/// </summary>
internal static class AppMenu
{
    /// <summary>
    /// The items Avalonia adds to the application menu on macOS, by the English header it gives each, and the key of
    /// <see cref="Strings"/> that names it in the interface language.
    /// </summary>
    private static readonly Dictionary<string, string> s_standardItems = new(StringComparer.Ordinal)
    {
        ["Services"] = nameof(Strings.MenuItem_Services),
        ["Hide Polhem MD"] = nameof(Strings.MenuItem_HideApp),
        ["Hide Others"] = nameof(Strings.MenuItem_HideOthers),
        ["Show All"] = nameof(Strings.MenuItem_ShowAll),
        ["Quit"] = nameof(Strings.MenuItem_Quit),
    };

    /// <summary>The application menu that macOS shows under the app's name.</summary>
    public static NativeMenu CreateApplicationMenu(AppSession appSession)
    {
        NativeMenu menu = [Item(nameof(Strings.MenuItem_About), () => AboutWindow.Show(null))];
        if (appSession.OffersUpdates)
        {
            menu.Add(Item(nameof(Strings.MenuItem_CheckForUpdates), () => _ = appSession.CheckForUpdatesNowAsync(null)));
        }
        menu.Add(new NativeMenuItemSeparator());
        menu.Add(Item(nameof(Strings.MenuItem_Settings), () => appSession.ShowSettings(null), Shortcuts.Command(Key.OemComma)));
        // NOTE: Avalonia appends Services, Hide, Hide Others, Show All and Quit to this menu once it shows it, with
        // English headers. Their actions are internal to Avalonia, so the items are kept and only renamed here.
        if (menu.Items is INotifyCollectionChanged items)
        {
            items.CollectionChanged += (_, e) => LocalizeStandardItems(e.NewItems);
        }
        return menu;
    }

    /// <summary>Names the items Avalonia added to the application menu in the interface language.</summary>
    internal static void LocalizeStandardItems(System.Collections.IList? added)
    {
        foreach (var item in added?.OfType<NativeMenuItem>() ?? [])
        {
            if (item.Header is { } header && s_standardItems.TryGetValue(header, out var key))
            {
                LocBindings.Bind(item, NativeMenuItem.HeaderProperty, key);
            }
        }
    }

    /// <summary>The menu bar of a document window.</summary>
    public static NativeMenu CreateWindowMenu(DocumentWindow window, AppSession appSession)
    {
        var file = new NativeMenu
        {
            Item(nameof(Strings.MenuItem_NewTab), window.NewDocument, Shortcuts.Command(Key.N)),
            Item(nameof(Strings.MenuItem_NewWindow), () => appSession.NewWindow(), Shortcuts.Command(Key.N, shift: true)),
            new NativeMenuItemSeparator(),
            Item(nameof(Strings.MenuItem_Open), () => _ = window.OpenAsync(), Shortcuts.Command(Key.O)),
            Item(nameof(Strings.MenuItem_OpenUrl), () => _ = window.OpenAddressAsync(), Shortcuts.Command(Key.L)),
            Item(nameof(Strings.MenuItem_OpenFolder), () => _ = window.OpenFolderAsync(), Shortcuts.Command(Key.O, shift: true)),
            Item(nameof(Strings.MenuItem_OpenGitHubRepository), () => _ = window.OpenGitHubRepositoryAsync()),
            Item(nameof(Strings.MenuItem_OpenDriveFolder), () => _ = window.OpenDriveFolderAsync()),
            Item(nameof(Strings.MenuItem_NewDriveFolder), () => _ = window.NewDriveFolderAsync()),
            Item(nameof(Strings.MenuItem_OpenDriveFile), () => _ = window.OpenDriveFilesAsync()),
            RecentMenu(window, appSession),
            Item(nameof(Strings.Workspace_Close), () => _ = window.CloseWorkspaceAsync()),
            new NativeMenuItemSeparator(),
            Item(nameof(Strings.MenuItem_Save), () => _ = window.ActiveDocument.SaveAsync(), Shortcuts.Command(Key.S)),
            Item(nameof(Strings.MenuItem_SaveAs), () => _ = window.ActiveDocument.SaveAsAsync(), Shortcuts.Command(Key.S, shift: true)),
            Item(nameof(Strings.MenuItem_Export), new NativeMenu
            {
                Item(nameof(Strings.MenuItem_ExportHtml), () => _ = window.ActiveDocument.ExportHtmlAsync()),
                Item(nameof(Strings.MenuItem_ExportPdf), () => _ = window.ActiveDocument.ExportPdfAsync()),
            }),
            new NativeMenuItemSeparator(),
            Item(nameof(Strings.MenuItem_CloseTab), window.CloseTab, Shortcuts.Command(Key.W)),
            Item(nameof(Strings.MenuItem_CloseWindow), window.Close, Shortcuts.Command(Key.W, shift: true)),
        };
        if (!OperatingSystem.IsMacOS())
        {
            file.Add(new NativeMenuItemSeparator());
            file.Add(Item(nameof(Strings.MenuItem_Settings), () => appSession.ShowSettings(window), Shortcuts.Command(Key.OemComma)));
        }

        // Undo and Redo go to the editor, or to the text box that has the caret; the clipboard commands to the control
        // that has the focus; Find and Replace to the editor, or Find to the preview while it has the focus.
        var edit = new NativeMenu
        {
            Item(nameof(Strings.MenuItem_Undo), window.Undo, Shortcuts.Command(Key.Z)),
            Item(nameof(Strings.MenuItem_Redo), window.Redo, Shortcuts.Command(Key.Z, shift: true)),
            new NativeMenuItemSeparator(),
            Item(nameof(Strings.MenuItem_Cut), window.Cut, Shortcuts.Command(Key.X)),
            Item(nameof(Strings.MenuItem_Copy), () => _ = window.CopyAsync(), Shortcuts.Command(Key.C)),
            Item(nameof(Strings.MenuItem_Paste), () => _ = window.PasteAsync(), Shortcuts.Command(Key.V)),
            Item(nameof(Strings.MenuItem_SelectAll), window.SelectAll, Shortcuts.Command(Key.A)),
            new NativeMenuItemSeparator(),
            Item(nameof(Strings.MenuItem_Find), window.Find, Shortcuts.Command(Key.F)),
            Item(nameof(Strings.MenuItem_Replace), window.Replace, Shortcuts.Replace),
            Item(nameof(Strings.MenuItem_FindInFolder), window.FindInFolder, DocumentWindow.FindInFolderGesture),
        };

        // Read and Edit are marked as a pair of choices, which Cmd+E, bound by the window, switches between; what the
        // window shows beside the document is marked with a check.
        var read = Toggle(Item(nameof(Strings.Mode_Read), () => window.SetMode(DocumentMode.Read)), MenuItemToggleType.Radio);
        var write = Toggle(Item(nameof(Strings.Mode_Edit), () => window.SetMode(DocumentMode.Edit)), MenuItemToggleType.Radio);
        var splitPreview = Toggle(Item(nameof(Strings.View_SplitPreview), window.ToggleSplitPreview, DocumentWindow.SplitPreviewGesture), MenuItemToggleType.CheckBox);
        var sidebar = Toggle(Item(nameof(Strings.Action_ToggleSidebar), window.ToggleSidebar, Shortcuts.Command(Key.L, shift: true)), MenuItemToggleType.CheckBox);
        var formattingBar = Toggle(Item(nameof(Strings.Action_ToggleFormattingBar), window.ToggleFormattingBar), MenuItemToggleType.CheckBox);
        var chat = Toggle(Item(nameof(Strings.Action_ToggleChat), window.ToggleChat, Shortcuts.Command(Key.J, shift: true)), MenuItemToggleType.CheckBox);

        void ShowViewState()
        {
            read.IsChecked = window.Mode == DocumentMode.Read;
            write.IsChecked = window.Mode == DocumentMode.Edit;
            splitPreview.IsChecked = window.Mode == DocumentMode.Edit && window.ActiveDocument.SplitPreview;
            sidebar.IsChecked = window.ShowsSidebar;
            formattingBar.IsChecked = window.ShowsFormattingBar;
            chat.IsChecked = window.ShowsChat;
        }
        ShowViewState();
        window.ViewChanged += (_, _) => ShowViewState();

        var view = new NativeMenu
        {
            read,
            write,
            new NativeMenuItemSeparator(),
            splitPreview,
            sidebar,
            formattingBar,
            new NativeMenuItemSeparator(),
            Item(nameof(Strings.MenuItem_ShowNextTab), () => window.ShowNextTab(1), new KeyGesture(Key.Tab, KeyModifiers.Control)),
            Item(nameof(Strings.MenuItem_ShowPreviousTab), () => window.ShowNextTab(-1), new KeyGesture(Key.Tab, KeyModifiers.Control | KeyModifiers.Shift)),
            new NativeMenuItemSeparator(),
            Item(nameof(Strings.MenuItem_Back), window.GoBack, Shortcuts.Command(Key.OemOpenBrackets)),
            Item(nameof(Strings.MenuItem_Forward), window.GoForward, Shortcuts.Command(Key.OemCloseBrackets)),
        };

        var ai = new NativeMenu
        {
            Item(nameof(Strings.MenuItem_EditWithAi), () => window.ActiveDocument.EditWithAi(), Shortcuts.Command(Key.J)),
            chat,
        };

        var menu = new NativeMenu
        {
            Item(nameof(Strings.Menu_File), file),
            Item(nameof(Strings.Menu_Edit), edit),
            Item(nameof(Strings.Menu_View), view),
            Item(nameof(Strings.Menu_Ai), ai),
            Item(nameof(Strings.Menu_Window), WindowMenu(window, appSession)),
        };
        var report = Item(nameof(Strings.MenuItem_ReportIssue), () => _ = window.Launcher.LaunchUriAsync(ProjectLinks.Issues));
        // On macOS, About and Check for Updates are in the application menu.
        NativeMenu help = [];
        if (!OperatingSystem.IsMacOS())
        {
            help.Add(Item(nameof(Strings.MenuItem_About), () => AboutWindow.Show(window)));
            if (appSession.OffersUpdates)
            {
                help.Add(Item(nameof(Strings.MenuItem_CheckForUpdates), () => _ = appSession.CheckForUpdatesNowAsync(window)));
            }
            help.Add(new NativeMenuItemSeparator());
        }
        help.Add(report);
        menu.Add(Item(nameof(Strings.Menu_Help), help));
        return menu;
    }

    /// <summary>
    /// The Window menu: the tabs of every window, a window's apart from the next, the tab shown in this window checked.
    /// Picking one shows it. The menu follows the tabs as they open, close and change.
    /// </summary>
    private static NativeMenu WindowMenu(DocumentWindow window, AppSession appSession)
    {
        var menu = new NativeMenu();
        var shown = string.Empty;
        void Fill()
        {
            var windows = appSession.Windows.Where(w => w.Tabs.Count > 0).ToList();
            var names = windows.Select(w => DocumentTabBar.Labels(w.Tabs)).ToList();
            var now = string.Join("\n\n", windows.Select((w, i) => string.Join("\n", names[i].Select((n, j) => $"{w.Tabs[j].GetHashCode()}|{n}|{w.Tabs[j] == window.ActiveDocument}"))));
            if (now == shown)
            {
                return;
            }
            shown = now;
            menu.Items.Clear();
            for (var i = 0; i < windows.Count; i++)
            {
                if (i > 0)
                {
                    menu.Items.Add(new NativeMenuItemSeparator());
                }
                var owner = windows[i];
                for (var j = 0; j < owner.Tabs.Count; j++)
                {
                    var tab = owner.Tabs[j];
                    menu.Items.Add(new NativeMenuItem
                    {
                        Header = names[i][j],
                        ToggleType = MenuItemToggleType.Radio,
                        IsChecked = tab == window.ActiveDocument,
                        Command = new RelayCommand(() =>
                        {
                            owner.ShowTab(tab);
                            owner.Activate();
                        }),
                    });
                }
            }
        }
        Fill();
        EventHandler changed = (_, _) => Fill();
        appSession.DocumentsChanged += changed;
        window.Closed += (_, _) => appSession.DocumentsChanged -= changed;
        return menu;
    }

    /// <summary>
    /// File > Open Recent: the workspaces opened lately, then the documents, the latest first in each, and Clear Menu
    /// below them; disabled while there are none. Picking one opens it in this window. The menu follows the lists as
    /// workspaces and documents open in any window.
    /// </summary>
    internal static NativeMenuItem RecentMenu(DocumentWindow window, AppSession appSession)
    {
        var menu = new NativeMenu();
        var item = Item(nameof(Strings.MenuItem_OpenRecent), menu);
        var clear = Item(nameof(Strings.MenuItem_ClearRecent), appSession.ClearRecent);
        void Fill()
        {
            var workspaces = appSession.Settings.RecentWorkspaces.ToList();
            var workspaceLabels = RecentWorkspaceList.Labels(workspaces);
            var recent = appSession.Settings.RecentDocuments.ToList();
            var labels = RecentDocumentList.Labels(recent);
            menu.Items.Clear();
            for (var i = 0; i < workspaces.Count; i++)
            {
                var workspace = workspaces[i];
                var (name, detail) = workspaceLabels[i];
                menu.Items.Add(new NativeMenuItem
                {
                    Header = detail.Length == 0 ? name : $"{name} — {detail}",
                    ToolTip = RecentWorkspaceList.FullName(workspace),
                    Command = new RelayCommand(() => _ = appSession.OpenRecentWorkspaceAsync(workspace, window)),
                });
            }
            if (workspaces.Count > 0 && recent.Count > 0)
            {
                menu.Items.Add(new NativeMenuItemSeparator());
            }
            for (var i = 0; i < recent.Count; i++)
            {
                var document = recent[i];
                menu.Items.Add(new NativeMenuItem
                {
                    Header = labels[i],
                    ToolTip = RecentDocumentList.FullName(document),
                    Command = new RelayCommand(() => _ = appSession.OpenRecentAsync(document, window)),
                });
            }
            if (workspaces.Count + recent.Count > 0)
            {
                menu.Items.Add(new NativeMenuItemSeparator());
            }
            menu.Items.Add(clear);
            item.IsEnabled = workspaces.Count + recent.Count > 0;
        }
        Fill();
        EventHandler changed = (_, _) => Fill();
        appSession.RecentDocumentsChanged += changed;
        window.Closed += (_, _) => appSession.RecentDocumentsChanged -= changed;
        return item;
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

    /// <summary>A menu item whose header is a key of <see cref="Strings"/>, following the interface language.</summary>
    private static NativeMenuItem Item(string key, Action action, KeyGesture? gesture = null) =>
        LocBindings.Bind(new NativeMenuItem { Gesture = gesture, Command = new RelayCommand(action) }, NativeMenuItem.HeaderProperty, key);

    /// <summary>A menu of the menu bar whose title is a key of <see cref="Strings"/>.</summary>
    /// <remarks>macOS may keep showing a menu bar title in the language the app started in; the items follow at once.</remarks>
    private static NativeMenuItem Item(string key, NativeMenu menu) =>
        LocBindings.Bind(new NativeMenuItem { Menu = menu }, NativeMenuItem.HeaderProperty, key);

    private static NativeMenuItem Toggle(NativeMenuItem item, MenuItemToggleType type)
    {
        item.ToggleType = type;
        return item;
    }
}
