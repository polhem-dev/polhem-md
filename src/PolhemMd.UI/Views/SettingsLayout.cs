using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>The pieces the settings pages are laid out with.</summary>
internal static class SettingsLayout
{
    /// <summary>A note in the secondary color: a key of <see cref="Strings"/>, following the interface language.</summary>
    public static TextBlock Note(string key) => Note(() => Loc.T(key));

    /// <summary>A note in the secondary color whose text is worked out again whenever the language changes.</summary>
    public static TextBlock Note(Func<string> text) =>
        LocBindings.Bind(AppTheme.Secondary(new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12 }), TextBlock.TextProperty, text);

    /// <summary>
    /// Fills a list with texts that follow the interface language, keeping the choice made. The list is filled anew on
    /// a change of language, while <paramref name="filling"/> is set so a handler can tell that apart from the user's choice.
    /// </summary>
    public static void Choices(ComboBox box, Func<IReadOnlyList<string>> items, int selected, StrongBox<bool> filling)
    {
        var first = true;
        Loc.Follow(box, () =>
        {
            var index = first ? selected : box.SelectedIndex;
            first = false;
            filling.Value = true;
            box.ItemsSource = items();
            box.SelectedIndex = index;
            filling.Value = false;
        });
    }

    /// <summary>
    /// Rows of a label, a key of <see cref="Strings"/>, and a control; a row with an empty label puts its control under the
    /// one above.
    /// </summary>
    public static Grid Form(params (string Label, Control Control)[] rows)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("120,*"), RowSpacing = 8 };
        for (var i = 0; i < rows.Length; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var (label, control) = rows[i];
            if (label.Length > 0)
            {
                var text = LocBindings.Bind(new TextBlock { VerticalAlignment = VerticalAlignment.Center }, TextBlock.TextProperty, label);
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
        var grid = new Grid();
        grid.Children.Add(left);
        grid.Children.Add(form);
        bool? narrow = null;
        void Arrange(double width)
        {
            var isNarrow = width < NarrowWidth;
            if (isNarrow == narrow)
            {
                return;
            }
            narrow = isNarrow;
            var gap = AppTheme.Space4 + AppTheme.Space2;
            grid.ColumnDefinitions = isNarrow ? new ColumnDefinitions("*") : new ColumnDefinitions($"170,{gap},*");
            grid.RowDefinitions = isNarrow ? new RowDefinitions($"160,{gap},*") : new RowDefinitions("*");
            Grid.SetColumn(form, isNarrow ? 0 : 2);
            Grid.SetRow(form, isNarrow ? 2 : 0);
        }
        Arrange(double.PositiveInfinity);
        grid.SizeChanged += (_, e) => Arrange(e.NewSize.Width);
        return grid;
    }

    /// <summary>
    /// The width below which <see cref="ListAndForm"/> puts the list above the form rather than beside it, as on a phone.
    /// </summary>
    internal const double NarrowWidth = 520;
}
