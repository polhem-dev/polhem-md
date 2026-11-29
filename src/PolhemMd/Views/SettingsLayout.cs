using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace PolhemMd.Views;

/// <summary>The pieces the settings pages are laid out with.</summary>
internal static class SettingsLayout
{
    public static TextBlock Note(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap, Opacity = 0.7, FontSize = 12 };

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

    /// <summary>A list with add and remove buttons under it, beside the form for the item chosen in it.</summary>
    public static Grid ListAndForm(ListBox list, Button add, Button remove, Control form)
    {
        add.Content = "+";
        remove.Content = "−";
        add.MinWidth = remove.MinWidth = 32;
        add.HorizontalContentAlignment = remove.HorizontalContentAlignment = HorizontalAlignment.Center;
        var left = new DockPanel();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(0, 6, 0, 0), Children = { add, remove } };
        DockPanel.SetDock(buttons, Dock.Bottom);
        left.Children.Add(buttons);
        left.Children.Add(new Border
        {
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 0x80, 0x80, 0x80)),
            CornerRadius = new CornerRadius(4),
            Child = list,
        });
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("170,16,*") };
        grid.Children.Add(left);
        Grid.SetColumn(form, 2);
        grid.Children.Add(form);
        return grid;
    }
}
