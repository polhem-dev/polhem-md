using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>The pieces the settings pages are laid out with.</summary>
internal static class SettingsLayout
{
    public static TextBlock Note(string text) => AppTheme.Secondary(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 12 });

    /// <summary>Rows of a label and a control; a row with an empty label puts its control under the one above.</summary>
    public static Grid Form(params (string Label, Control Control)[] rows)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("100,*"), RowSpacing = 8 };
        for (var i = 0; i < rows.Length; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var (label, control) = rows[i];
            if (label.Length > 0)
            {
                var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetRow(text, i);
                grid.Children.Add(text);
            }
            Grid.SetRow(control, i);
            Grid.SetColumn(control, 1);
            grid.Children.Add(control);
        }
        return grid;
    }

    /// <summary>
    /// A list with its add and remove buttons in a bar joined to its bottom edge, as macOS lays out such lists, beside
    /// the form for the item chosen in it.
    /// </summary>
    public static Grid ListAndForm(ListBox list, Button add, Button remove, Control form)
    {
        add.Width = add.Height = remove.Width = remove.Height = 24;
        add.CornerRadius = remove.CornerRadius = new CornerRadius(0);
        var buttons = AppTheme.Bind(
            AppTheme.Bind(
                new Border
                {
                    BorderThickness = new Thickness(0, 1, 0, 0),
                    Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { add, remove } },
                },
                Border.BorderBrushProperty,
                AppTheme.Divider),
            Border.BackgroundProperty,
            AppTheme.PanelBackground);
        var inside = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Bottom);
        inside.Children.Add(buttons);
        inside.Children.Add(list);
        var left = AppTheme.Bind(
            new Border { BorderThickness = new Thickness(1), CornerRadius = AppTheme.SmallRadius, ClipToBounds = true, Child = inside },
            Border.BorderBrushProperty,
            AppTheme.Divider);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions($"170,{AppTheme.Space4 + AppTheme.Space2},*") };
        grid.Children.Add(left);
        Grid.SetColumn(form, 2);
        grid.Children.Add(form);
        return grid;
    }
}
