using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Input;
using Avalonia.Interactivity;
using PolhemMd.GitHub;

namespace PolhemMd.Views;

/// <summary>
/// A desktop window that holds a <see cref="DocumentWorkbench"/>, with what only a window has: the menu bar, the
/// window's title, the newer version in the status bar, and the question about unsaved changes before it closes.
/// </summary>
internal sealed partial class DocumentWindow : Window, IWorkbenchHost
{
    private readonly AppSession _appSession;
    private bool _closeConfirmed;

    /// <summary>The element that last had the keyboard focus, for text that arrives while nothing has it.</summary>
    private InputElement? _lastFocused;

    /// <summary>Whether text is being given to <see cref="_lastFocused"/>, whose event comes back up to the window.</summary>
    private bool _forwardingText;

    /// <summary>
    /// Gives text that arrived while nothing had the focus to the element that last had it, as text the macOS emoji
    /// picker inserts does: the picker runs in a process of its own, and while it is in front the window has no focused
    /// element (#346).
    /// </summary>
    private void OnUnfocusedTextInput(object? sender, TextInputEventArgs e)
    {
        if (_forwardingText || e.Handled || string.IsNullOrEmpty(e.Text) || FocusManager?.GetFocusedElement() is not null
            || _lastFocused is not { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } target
            || target == this || TopLevel.GetTopLevel(target) != this)
        {
            return;
        }
        var forwarded = new TextInputEventArgs { RoutedEvent = TextInputEvent, Text = e.Text };
        _forwardingText = true;
        try
        {
            target.RaiseEvent(forwarded);
        }
        finally
        {
            _forwardingText = false;
        }
        e.Handled = forwarded.Handled;
    }

    public DocumentWindow(AppSession appSession)
    {
        _appSession = appSession;
        AddHandler(GotFocusEvent, (_, e) => _lastFocused = e.Source as InputElement, RoutingStrategies.Bubble, true);
        AddHandler(TextInputEvent, OnUnfocusedTextInput, RoutingStrategies.Bubble);
        Width = 1200;
        Height = 800;
        MinWidth = 480;
        MinHeight = 320;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        // The size above can be larger than a small screen's work area, which leaves the title bar above the top edge
        // on Windows (#354). The window opens maximized, and that size is what leaving the maximized state gives.
        WindowState = WindowState.Maximized;

        var mac = OperatingSystem.IsMacOS();
        Workbench = new DocumentWorkbench(appSession, this, CreateUpdateControl(), toolbarIsTitleBar: mac);
        var root = new DockPanel();
        var menu = AppMenu.CreateWindowMenu(this, appSession);
        NativeMenu.SetMenu(this, menu);
        if (!mac)
        {
            var menuBar = new NativeMenuBar();
            DockPanel.SetDock(menuBar, Dock.Top);
            root.Children.Add(menuBar);
            AppMenu.BindShortcuts(this, menu);
        }
        root.Children.Add(Workbench);
        Content = root;
        if (mac)
        {
            ExtendClientAreaToDecorationsHint = true;
            ExtendClientAreaTitleBarHeightHint = Workbench.Toolbar.Child!.Height;
        }

        Deactivated += (_, _) => Workbench.OnHostDeactivated();
        Activated += (_, _) => Workbench.OnHostActivated();
        Closing += OnClosing;
        Closed += (_, _) => Workbench.Dispose();
    }

    /// <summary>The state the window had before it was minimized, which bringing it back returns it to.</summary>
    private WindowState _stateBeforeMinimized = WindowState.Maximized;

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == WindowStateProperty && WindowState != WindowState.Minimized)
        {
            _stateBeforeMinimized = WindowState;
            // Posted, because the platform has not given the window its restored bounds yet when the state changes.
            Avalonia.Threading.Dispatcher.UIThread.Post(FitRestoredBoundsToScreen, Avalonia.Threading.DispatcherPriority.Background);
        }
    }

    /// <inheritdoc/>
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        FitRestoredBoundsToScreen();
    }

    /// <summary>
    /// Shrinks and moves the window, when it is neither maximized nor minimized, so that all of it, the title bar
    /// included, is inside the work area of its screen (#354).
    /// </summary>
    internal void FitRestoredBoundsToScreen()
    {
        if (WindowState != WindowState.Normal || !IsVisible || Screens.ScreenFromWindow(this) is not { } screen)
        {
            return;
        }
        var scaling = screen.Scaling;
        var client = ClientSize;
        var frame = FrameSize ?? client;
        var bounds = new PixelRect(Position, PixelSize.FromSize(frame, scaling));
        var fitted = WindowPlacement.FitInside(bounds, screen.WorkingArea);
        if (fitted == bounds)
        {
            return;
        }
        if (fitted.Size != bounds.Size)
        {
            // The frame around the client area keeps its thickness, so only the client area gives way.
            Width = Math.Max(MinWidth, fitted.Width / scaling - (frame.Width - client.Width));
            Height = Math.Max(MinHeight, fitted.Height / scaling - (frame.Height - client.Height));
        }
        Position = fitted.Position;
    }

    /// <summary>Brings the window to the front, out of the minimized state when it is in it.</summary>
    public void BringToFront()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = _stateBeforeMinimized;
        }
        Activate();
    }

    /// <summary>The documents, the sidebar, the chat and the bars around them.</summary>
    public DocumentWorkbench Workbench { get; }

    /// <inheritdoc/>
    public Task<TResult> ShowAsync<TResult>(DialogForm<TResult> form) => DialogWindow.ShowAsync(this, form);

    /// <inheritdoc/>
    public Task<GitHubRepository?> PickRepositoryAsync() =>
        GitHubRepositoryDialog.ShowAsync(
            this,
            _appSession.GitHubSession,
            () => _appSession.GitHubClient,
            () => _appSession.ShowConnection(this, ConnectionService.GitHub));

    /// <inheritdoc/>
    public void OnTitleChanged(string title) => Title = OperatingSystem.IsMacOS() ? title : $"{title} - Polhem MD";

    /// <summary>Asks about the changes of every tab that has some, as closing each tab would, before the window closes.</summary>
    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_closeConfirmed)
        {
            return;
        }
        var asking = Workbench.Tabs.Where(t => t.HasChangesToAskAbout()).ToList();
        if (asking.Count == 0)
        {
            return;
        }
        e.Cancel = true;
        foreach (var tab in asking)
        {
            Workbench.ShowTab(tab);
            if (!await tab.ConfirmCloseAsync())
            {
                return;
            }
        }
        _closeConfirmed = true;
        Close();
    }
}
