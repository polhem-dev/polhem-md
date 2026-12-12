using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The newer version of the app, when there is one, at the right of the status bar: a quiet mark that does not
/// interrupt the work, and opens what changed in the version when clicked.
/// </summary>
internal sealed partial class DocumentWindow
{
    private Button _update = null!;
    private TextBlock _updateText = null!;

    /// <summary>What the status bar says of a newer version, or <see langword="null"/> when it shows none; for tests.</summary>
    internal string? UpdateText => _update.IsVisible ? _updateText.Text : null;

    /// <summary>Shows the newer version, as clicking it in the status bar does; for tests.</summary>
    internal void ShowUpdate() => _appSession.ShowAvailableUpdate(this);

    private Button CreateUpdateControl()
    {
        _updateText = new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Foreground = AppTheme.AccentForeground };
        _update = new Button
        {
            IsVisible = false,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(AppTheme.Space1, 0),
            Margin = new Thickness(AppTheme.Space3, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = _updateText,
        };
        _update.Click += (_, _) => ShowUpdate();
        _appSession.AvailableUpdateChanged += OnAvailableUpdateChanged;
        Closed += (_, _) => _appSession.AvailableUpdateChanged -= OnAvailableUpdateChanged;
        Loc.Follow(this, UpdateUpdateControl);
        return _update;
    }

    private void OnAvailableUpdateChanged(object? sender, EventArgs e) => UpdateUpdateControl();

    private void UpdateUpdateControl()
    {
        var release = _appSession.AvailableUpdate;
        _update.IsVisible = release is not null;
        _updateText.Text = release is null ? null : Loc.F(nameof(Strings.Status_UpdateAvailable), release.Version);
        var tip = release is null ? null : Loc.T(nameof(Strings.Status_UpdateTip));
        ToolTip.SetTip(_update, tip);
        Avalonia.Automation.AutomationProperties.SetName(_update, release is null ? null : $"{_updateText.Text}. {tip}");
    }
}
