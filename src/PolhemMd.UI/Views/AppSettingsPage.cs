using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The single-view UI's settings: the kinds of settings in a list, each opening a <see cref="SettingsKindPage"/> with
/// the content the desktop's settings window shows for it.
/// </summary>
/// <remarks>
/// One <see cref="SettingsEditor"/> serves the list and its pages, so drafts of models and commands that were not saved
/// are kept while the user moves between them, and dropped when the settings are left, as Cancel drops them on the
/// desktop.
/// </remarks>
internal sealed class AppSettingsPage : ContentPage
{
    private readonly MainView _main;

    public AppSettingsPage(MainView main, AppSessionBase appSession)
    {
        _main = main;
        Header = MainView.PageTitle(Loc.T(nameof(Strings.Settings_Title)));
        Editor = new SettingsEditor(appSession, []);
        Editor.LoadKeys();
        Rows =
        [
            Row(AppIcons.Settings, nameof(Strings.Page_General), SettingsPage.General),
            Row(AppIcons.Bot, nameof(Strings.Page_Models), SettingsPage.Models),
            Row(AppIcons.Command, nameof(Strings.Page_Commands), SettingsPage.Commands),
            Row(AppIcons.Plug, nameof(Strings.Page_Connections), SettingsPage.Connections),
        ];
        var list = new StackPanel { Margin = new Thickness(0, AppTheme.Space2) };
        list.Children.AddRange(Rows);
        Content = new ScrollViewer { Content = list };
    }

    /// <summary>The settings this page and its kinds' pages change.</summary>
    internal SettingsEditor Editor { get; }

    /// <summary>The rows that open the kinds of settings, in the order of <see cref="SettingsPage"/>.</summary>
    internal IReadOnlyList<Button> Rows { get; }

    protected override Type StyleKeyOverride => typeof(ContentPage);

    /// <summary>Lets go of the session's events once the settings are left, rather than covered by one of its pages.</summary>
    protected override void OnNavigatedFrom(NavigatedFromEventArgs args)
    {
        base.OnNavigatedFrom(args);
        if (args.NavigationType != NavigationType.Push)
        {
            Editor.Close();
        }
    }

    private Button Row(Geometry icon, string key, SettingsPage page)
    {
        var chevron = new IconGlyph(AppIcons.ChevronDown, 16) { RenderTransform = new RotateTransform(-90) };
        var label = LocBindings.Bind(new TextBlock { VerticalAlignment = VerticalAlignment.Center }, TextBlock.TextProperty, key);
        var content = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(chevron, Dock.Right);
        content.Children.Add(chevron);
        var start = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = AppTheme.Space3,
            Children = { new IconGlyph(icon, 20), label },
        };
        content.Children.Add(start);
        var row = new Button
        {
            Content = content,
            MinHeight = 48,
            Padding = new Thickness(AppTheme.Space4, 0),
            CornerRadius = new CornerRadius(0),
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        LocBindings.Bind(row, AutomationProperties.NameProperty, key);
        row.Click += (_, _) => _ = _main.Pages.PushAsync(new SettingsKindPage(_main, Editor, page, key));
        return row;
    }
}
