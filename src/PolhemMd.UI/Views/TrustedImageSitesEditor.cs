using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Documents;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The sites whose images a document from the web loads at once, on the General page: each with a button that removes
/// it, and a field to add one (polhem-dev/polhem-md#368).
/// </summary>
internal sealed class TrustedImageSitesEditor : StackPanel
{
    private const double FieldWidth = 220;

    private readonly AppSettings _settings;
    private readonly Action _changed;
    private readonly StackPanel _rows = new();
    private readonly Border _list;
    private readonly TextBox _field;
    private readonly TextBlock _error;

    /// <param name="settings">The settings whose <see cref="AppSettings.TrustedImageSites"/> are edited.</param>
    /// <param name="changed">Called after a site is added or removed, to keep the settings.</param>
    public TrustedImageSitesEditor(AppSettings settings, Action changed)
    {
        _settings = settings;
        _changed = changed;
        Spacing = AppTheme.Space1;
        // Indented under the check box above, whose choice decides whether the list is used.
        Margin = new Thickness(28, 0, 0, AppTheme.Space1);
        var label = AppTheme.Secondary(LocBindings.Bind(new TextBlock { TextWrapping = TextWrapping.Wrap }, TextBlock.TextProperty, nameof(Strings.Settings_TrustedImageSites)));
        _list = AppTheme.Bind(
            new Border { BorderThickness = new Thickness(1), CornerRadius = AppTheme.SmallRadius, Child = _rows, Width = FieldWidth + IconButtonLook.Size + AppTheme.Space1, HorizontalAlignment = HorizontalAlignment.Left },
            Border.BorderBrushProperty,
            AppTheme.Divider);
        _field = new TextBox { PlaceholderText = "img.shields.io", Width = FieldWidth };
        _field.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                AddTyped();
            }
        };
        _field.TextChanged += (_, _) => _error!.IsVisible = false;
        var add = new IconButton(AppIcons.Plus, nameof(Strings.Settings_TrustedImageSites_Add)) { VerticalAlignment = VerticalAlignment.Center };
        add.Click += (_, _) => AddTyped();
        _error = AppTheme.Bind(
            LocBindings.Bind(new TextBlock { IsVisible = false, FontSize = 12, TextWrapping = TextWrapping.Wrap }, TextBlock.TextProperty, nameof(Strings.Settings_TrustedImageSites_Invalid)),
            TextBlock.ForegroundProperty,
            AppTheme.ErrorText);
        Children.Add(label);
        Children.Add(_list);
        Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.Space1, Children = { _field, add } });
        Children.Add(_error);
        // The document's bar adds sites too, so the list is read again whenever it shows.
        AttachedToVisualTree += (_, _) => Fill();
        Loc.Follow(this, Fill);
    }

    /// <summary>The sites listed; for tests.</summary>
    internal IReadOnlyList<string> Sites => [.. _settings.TrustedImageSites];

    /// <summary>Whether the field's text was refused as no site; for tests.</summary>
    internal bool ShowsError => _error.IsVisible;

    /// <summary>Adds the site typed in the field, as Enter or the add button does; text that names no site is refused.</summary>
    internal void Add(string text)
    {
        _field.Text = text;
        AddTyped();
    }

    /// <summary>Removes a site, as its button does.</summary>
    internal void Remove(string host)
    {
        if (_settings.TrustedImageSites.RemoveAll(s => string.Equals(s, host, StringComparison.OrdinalIgnoreCase)) > 0)
        {
            _changed();
            Fill();
        }
    }

    private void AddTyped()
    {
        _error.IsVisible = !ImageSites.TryReadHost(_field.Text, out var host);
        if (_error.IsVisible)
        {
            return;
        }
        if (ImageSites.Add(_settings.TrustedImageSites, [host]))
        {
            _changed();
            Fill();
        }
        _field.Text = string.Empty;
    }

    private void Fill()
    {
        _rows.Children.Clear();
        foreach (var host in _settings.TrustedImageSites)
        {
            var name = new TextBlock { Text = host, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            var remove = new IconButton(AppIcons.X, Loc.F(nameof(Strings.Settings_TrustedImageSites_Remove), host));
            remove.Click += (_, _) => Remove(host);
            DockPanel.SetDock(remove, Dock.Right);
            _rows.Children.Add(new DockPanel { Margin = new Thickness(AppTheme.Space2, 0, 0, 0), Children = { remove, name } });
        }
        _list.IsVisible = _rows.Children.Count > 0;
    }
}
