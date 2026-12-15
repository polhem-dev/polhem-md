using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The toolbar button whose menu holds what the desktop's menu bar has and the workbench shows nowhere else, for a layout
/// with no menu bar (polhem-dev/polhem-md#342).
/// </summary>
internal static class MoreActionsButton
{
    /// <summary>A button whose menu acts on <paramref name="workbench"/>.</summary>
    public static IconButton Create(DocumentWorkbench workbench, AppSessionBase appSession)
    {
        var recent = Item(nameof(Strings.MenuItem_OpenRecent), null);
        var formattingBar = Item(nameof(Strings.Action_ToggleFormattingBar), workbench.ToggleFormattingBar);
        formattingBar.ToggleType = MenuItemToggleType.CheckBox;
        var splitPreview = Item(nameof(Strings.View_SplitPreview), workbench.ToggleSplitPreview, Shortcuts.SplitPreview);
        splitPreview.ToggleType = MenuItemToggleType.CheckBox;

        var flyout = new MenuFlyout
        {
            Placement = PlacementMode.BottomEdgeAlignedRight,
            Items =
            {
                Heading(nameof(Strings.Menu_File)),
                recent,
                Item(nameof(Strings.MenuItem_OpenDriveFile), () => _ = workbench.OpenDriveFilesAsync()),
                Item(nameof(Strings.MenuItem_NewDriveFolder), () => _ = workbench.NewDriveFolderAsync()),
                new Separator(),
                Heading(nameof(Strings.Menu_Edit)),
                Item(nameof(Strings.MenuItem_Find), workbench.Find, Shortcuts.Command(Key.F)),
                Item(nameof(Strings.MenuItem_Replace), workbench.Replace, Shortcuts.Replace),
                Item(nameof(Strings.MenuItem_FindInFolder), workbench.FindInFolder, DocumentWorkbench.FindInFolderGesture),
                new Separator(),
                Heading(nameof(Strings.Menu_View)),
                formattingBar,
                splitPreview,
            },
        };
        // The menu is filled as it opens, so the recent list and the checks are those of the moment.
        flyout.Opening += (_, _) =>
        {
            FillRecent(recent, workbench, appSession);
            formattingBar.IsChecked = workbench.ShowsFormattingBar;
            splitPreview.IsChecked = workbench.Mode == DocumentMode.Edit && workbench.ActiveDocument.SplitPreview;
        };
        return new IconButton(AppIcons.Ellipsis, nameof(Strings.Sidebar_More)) { Flyout = flyout };
    }

    /// <summary>
    /// Fills Open Recent as File > Open Recent is: the workspaces opened lately, then the documents, the latest first in
    /// each, and Clear Menu below them; disabled while there are none.
    /// </summary>
    private static void FillRecent(MenuItem menu, DocumentWorkbench workbench, AppSessionBase appSession)
    {
        var workspaces = appSession.Settings.RecentWorkspaces.ToList();
        var workspaceLabels = RecentWorkspaceList.Labels(workspaces);
        var documents = appSession.Settings.RecentDocuments.ToList();
        var documentLabels = RecentDocumentList.Labels(documents);
        menu.Items.Clear();
        for (var i = 0; i < workspaces.Count; i++)
        {
            var workspace = workspaces[i];
            var (name, detail) = workspaceLabels[i];
            var item = new MenuItem { Header = detail.Length == 0 ? name : $"{name} — {detail}" };
            ToolTip.SetTip(item, RecentWorkspaceList.FullName(workspace));
            item.Click += (_, _) => _ = workbench.OpenRecentWorkspaceAsync(workspace);
            menu.Items.Add(item);
        }
        if (workspaces.Count > 0 && documents.Count > 0)
        {
            menu.Items.Add(new Separator());
        }
        for (var i = 0; i < documents.Count; i++)
        {
            var document = documents[i];
            var item = new MenuItem { Header = documentLabels[i] };
            ToolTip.SetTip(item, RecentDocumentList.FullName(document));
            item.Click += (_, _) => _ = workbench.OpenRecentDocumentAsync(document);
            menu.Items.Add(item);
        }
        if (workspaces.Count + documents.Count > 0)
        {
            menu.Items.Add(new Separator());
        }
        menu.Items.Add(Item(nameof(Strings.MenuItem_ClearRecent), appSession.ClearRecent));
        menu.IsEnabled = workspaces.Count + documents.Count > 0;
    }

    /// <summary>A menu item whose header is a key of <see cref="Strings"/>, following the interface language.</summary>
    private static MenuItem Item(string key, Action? action, KeyGesture? gesture = null)
    {
        var item = LocBindings.Bind(new MenuItem { InputGesture = gesture }, HeaderedSelectingItemsControl.HeaderProperty, key);
        if (action is not null)
        {
            item.Click += (_, _) => action();
        }
        return item;
    }

    /// <summary>The name of a group of items, as the desktop's menu bar names its menus; it does nothing when picked.</summary>
    private static MenuItem Heading(string key)
    {
        var heading = Item(key, null);
        heading.IsEnabled = false;
        heading.FontSize = 11;
        return heading;
    }
}
