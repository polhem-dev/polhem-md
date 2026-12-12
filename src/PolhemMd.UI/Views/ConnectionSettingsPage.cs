using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The settings' Connections page, in two levels: a list with one row for each service Polhem MD connects to, giving its
/// name and how it is connected, and the service's card, which a row opens, with a way back to the list.
/// </summary>
/// <remarks>
/// In the single-view UI a row opens the card as a page of its own, whose top bar leads back to the list, rather than in
/// place of the list with a back button of the card's own.
/// </remarks>
internal sealed class ConnectionSettingsPage : UserControl
{
    private readonly ConnectionCard[] _cards;
    private readonly Button[] _rows;
    private readonly TextBlock[] _statuses;
    private readonly Control _list;
    private readonly Control _detail;
    private readonly TextBlock _detailTitle;
    private readonly ContentControl _detailBody;
    private readonly Button _back;
    private readonly Func<ConnectionCard, Task>? _openPage;
    private ConnectionCard? _opened;

    /// <param name="appSession">The session whose connections the page shows.</param>
    /// <param name="openPage">
    /// Shows a card as a page of its own, in the single-view UI; <see langword="null"/> on the desktop, where the card
    /// shows in place of the list.
    /// </param>
    public ConnectionSettingsPage(AppSessionBase appSession, Func<ConnectionCard, Task>? openPage = null)
    {
        _openPage = openPage;
        GitHub = new GitHubConnectionCard(appSession, singleView: openPage is not null);
        Drive = new DriveConnectionCard(appSession, singleView: openPage is not null);
        _cards = [GitHub, Drive];
        _statuses = new TextBlock[_cards.Length];
        _rows = new Button[_cards.Length];

        var rows = new StackPanel();
        for (var i = 0; i < _cards.Length; i++)
        {
            if (i > 0)
            {
                rows.Children.Add(AppTheme.Bind(new Border { Height = 1 }, Border.BackgroundProperty, AppTheme.Divider));
            }
            _rows[i] = Row(_cards[i], out _statuses[i]);
            rows.Children.Add(_rows[i]);
        }
        _list = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = AppTheme.Bind(
                new Border
                {
                    BorderThickness = new Thickness(1),
                    CornerRadius = AppTheme.MediumRadius,
                    ClipToBounds = true,
                    VerticalAlignment = VerticalAlignment.Top,
                    Child = rows,
                },
                Border.BorderBrushProperty,
                AppTheme.Divider),
        };

        _back = new IconButton(AppIcons.ArrowLeft, nameof(Strings.Connections_Back)) { VerticalAlignment = VerticalAlignment.Center };
        _back.Click += (_, _) => ShowList();
        _detailTitle = new TextBlock { FontSize = 15, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = AppTheme.Space2,
            Margin = new Thickness(0, 0, 0, AppTheme.Space4),
            Children = { _back, _detailTitle },
        };
        _detailBody = new ContentControl();
        var detail = new DockPanel { IsVisible = false };
        DockPanel.SetDock(header, Dock.Top);
        detail.Children.Add(header);
        detail.Children.Add(new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = _detailBody });
        _detail = detail;

        Content = new Panel { Children = { _list, _detail } };
    }

    /// <summary>The GitHub card.</summary>
    internal GitHubConnectionCard GitHub { get; }

    /// <summary>The Google Drive card.</summary>
    internal DriveConnectionCard Drive { get; }

    /// <summary>The card open in place of the list, or null while the list shows; for tests.</summary>
    internal ConnectionCard? Opened => _opened;

    /// <summary>The list's row for a card; for tests.</summary>
    internal Button RowOf(ConnectionCard card) => _rows[Array.IndexOf(_cards, card)];

    /// <summary>The status line a card's row shows; for tests.</summary>
    internal string? StatusOf(ConnectionCard card) => _statuses[Array.IndexOf(_cards, card)].Text;

    /// <summary>Brings every service's status up to date, and the card open with it.</summary>
    public Task ActivateAsync() => Task.WhenAll(_cards.Select(card => card.ActivateAsync()));

    /// <summary>Shows a service's card.</summary>
    internal void Open(ConnectionService service) => Open(service == ConnectionService.GitHub ? GitHub : Drive);

    /// <summary>Shows a card, in place of the list or as a page of its own, as clicking its row does.</summary>
    internal void Open(ConnectionCard card)
    {
        if (_openPage is not null)
        {
            _ = _openPage(card);
            return;
        }
        _opened = card;
        _detailTitle.Text = card.Title;
        _detailBody.Content = card;
        _list.IsVisible = false;
        _detail.IsVisible = true;
        _back.Focus();
    }

    /// <summary>Goes back from a card to the list, as the back button does, and puts the focus on the card's row.</summary>
    internal void ShowList()
    {
        var opened = _opened;
        _opened = null;
        _detail.IsVisible = false;
        _list.IsVisible = true;
        if (opened is not null)
        {
            RowOf(opened).Focus();
        }
    }

    /// <summary>Stops following the connections, and cancels connecting GitHub, once the settings window closes.</summary>
    public void Detach()
    {
        foreach (var card in _cards)
        {
            card.Detach();
        }
    }

    private Button Row(ConnectionCard card, out TextBlock status)
    {
        var glyph = new IconGlyph(card.Icon, 24) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, AppTheme.Space3, 0) };
        var arrow = AppTheme.Bind(new IconGlyph(AppIcons.ArrowRight, 16) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(AppTheme.Space3, 0, 0, 0) }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        var line = AppTheme.Secondary(new TextBlock { FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
        var text = new StackPanel
        {
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { new TextBlock { Text = card.Title, FontWeight = FontWeight.SemiBold }, line },
        };
        var content = new DockPanel();
        DockPanel.SetDock(glyph, Dock.Left);
        DockPanel.SetDock(arrow, Dock.Right);
        content.Children.Add(glyph);
        content.Children.Add(arrow);
        content.Children.Add(text);

        var row = new Button
        {
            Content = content,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(AppTheme.Space4, AppTheme.Space3),
            CornerRadius = new CornerRadius(0),
            BorderThickness = new Thickness(0),
            // Transparent until the theme's hover and pressed states give it a background.
            Background = Brushes.Transparent,
        };
        AutomationProperties.SetName(row, card.Title);
        row.Click += (_, _) => Open(card);
        void Update()
        {
            line.Text = card.Status;
            AutomationProperties.SetHelpText(row, card.Status);
        }
        card.StatusChanged += (_, _) => Update();
        Loc.Follow(row, Update);
        status = line;
        return row;
    }
}
