using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The AI chat about the page's document: a panel over the lower part of the page on a phone, which a handle makes taller
/// or shorter, and a column at the right on a wide screen, as on the desktop.
/// </summary>
internal sealed partial class DocumentPage
{
    /// <summary>How wide the chat column is on a wide screen.</summary>
    internal const double ChatColumnWidth = 360;

    private const double MinSheetShare = 0.25;
    private const double MaxSheetShare = 0.9;

    private readonly Grid _layout = new() { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
    private readonly Border _sheet;
    private readonly Border _column;
    private readonly Border _sheetChat = new();
    private ChatPanel? _chat;
    private bool _showChat;
    private double _sheetShare = 0.6;
    private double? _dragStart;
    private double _dragShare;

    /// <summary>Shows and hides the chat.</summary>
    internal IconToggleButton ChatButton { get; }

    /// <summary>The chat, once it was first shown.</summary>
    internal ChatPanel? Chat => _chat;

    /// <summary>Whether the chat shows; for tests.</summary>
    internal bool ShowsChat => _showChat;

    /// <summary>Whether the chat shows as a panel over the lower part of the page, rather than as a column; for tests.</summary>
    internal bool ShowsChatAsSheet => _sheet.IsVisible;

    /// <summary>The share of the page's height the chat panel takes on a phone, as dragged; for tests.</summary>
    internal double SheetShare => _sheetShare;

    /// <summary>The height of the chat panel; for tests.</summary>
    internal double SheetHeight => _sheet.Height;

    /// <summary>The handle along the top of the chat panel; for tests.</summary>
    internal Control SheetHandle { get; }

    private IconToggleButton CreateChatButton()
    {
        var button = new IconToggleButton(AppIcons.Sparkles, nameof(Localization.Strings.Action_ToggleChat), Shortcuts.ToggleChat);
        button.Click += (_, _) => ToggleChat();
        NotePointer(button);
        KeyBindings.Add(new KeyBinding { Gesture = Shortcuts.ToggleChat, Command = new RelayCommand(ToggleChat) });
        return button;
    }

    private (Border Sheet, Border Column, Control Handle) CreateChatPlaces()
    {
        var grip = AppTheme.Bind(new Border { Width = 36, Height = 4, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, Border.BackgroundProperty, AppTheme.Divider);
        var handle = new Border { Height = 20, Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.SizeNorthSouth), Child = grip };
        handle.PointerPressed += OnHandlePressed;
        handle.PointerMoved += OnHandleMoved;
        handle.PointerReleased += (_, _) => _dragStart = null;
        handle.PointerCaptureLost += (_, _) => _dragStart = null;
        var sheetContent = new DockPanel();
        DockPanel.SetDock(handle, Dock.Top);
        sheetContent.Children.Add(handle);
        sheetContent.Children.Add(_sheetChat);
        var sheet = new Border
        {
            VerticalAlignment = VerticalAlignment.Bottom,
            CornerRadius = new CornerRadius(12, 12, 0, 0),
            BorderThickness = new Thickness(0, 1, 0, 0),
            ClipToBounds = true,
            IsVisible = false,
            Child = sheetContent,
        };
        AppTheme.Bind(sheet, Border.BackgroundProperty, AppTheme.PanelBackground);
        AppTheme.Bind(sheet, Border.BorderBrushProperty, AppTheme.Divider);
        var column = new Border { Width = ChatColumnWidth, BorderThickness = new Thickness(1, 0, 0, 0), IsVisible = false };
        AppTheme.Bind(column, Border.BackgroundProperty, AppTheme.PanelBackground);
        AppTheme.Bind(column, Border.BorderBrushProperty, AppTheme.Divider);
        Grid.SetColumn(column, 1);
        _layout.Children.Add(View);
        _layout.Children.Add(sheet);
        _layout.Children.Add(column);
        _layout.SizeChanged += (_, _) => PlaceSheet();
        return (sheet, column, handle);
    }

    /// <summary>Shows the chat, or hides it.</summary>
    internal void ToggleChat()
    {
        _showChat = !_showChat;
        if (_showChat && _chat is null)
        {
            _chat = new ChatPanel(_appSession, View, closes: true);
            _chat.HideRequested += (_, _) => ToggleChat();
        }
        ApplyChat();
        if (_showChat)
        {
            _chat!.ShowHints();
            // On a touch screen the keyboard would cover half the page at once; it opens when the prompt is tapped.
            if (!_lastPressByTouch)
            {
                _chat.FocusPrompt();
            }
        }
    }

    /// <summary>Puts the chat where the width of the screen calls for: in the panel on a phone, in the column on a tablet.</summary>
    private void ApplyChat()
    {
        var wide = _main.IsWide;
        _sheet.IsVisible = _showChat && !wide;
        _column.IsVisible = _showChat && wide;
        ChatButton.IsChecked = _showChat;
        if (_chat is null)
        {
            return;
        }
        Decorator place = wide ? _column : _sheetChat;
        Decorator other = wide ? _sheetChat : _column;
        if (other.Child == _chat)
        {
            other.Child = null;
        }
        place.Child = _chat;
        PlaceSheet();
    }

    private void PlaceSheet() => _sheet.Height = Math.Max(0, _layout.Bounds.Height * (_keyboardOpen ? MaxSheetShare : _sheetShare));

    private void OnHandlePressed(object? sender, PointerPressedEventArgs e)
    {
        _dragStart = e.GetPosition(_layout).Y;
        _dragShare = _sheetShare;
        e.Pointer.Capture(SheetHandle);
        e.Handled = true;
    }

    /// <summary>Makes the panel taller as the handle goes up, and shorter as it goes down, within limits.</summary>
    private void OnHandleMoved(object? sender, PointerEventArgs e)
    {
        if (_dragStart is not { } start || _layout.Bounds.Height <= 0)
        {
            return;
        }
        var moved = start - e.GetPosition(_layout).Y;
        _sheetShare = Math.Clamp(_dragShare + moved / _layout.Bounds.Height, MinSheetShare, MaxSheetShare);
        PlaceSheet();
    }
}
