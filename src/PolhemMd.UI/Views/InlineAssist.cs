using System.ClientModel;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using Microsoft.Extensions.AI;
using Polhem.Markdown.Avalonia;
using PolhemMd.AI;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// Runs a command on the selection, or on the paragraph at the caret, in a card under it: the user types an instruction
/// or picks a command, the model's text streams into the card, and the user accepts it, tries again or discards it.
/// </summary>
/// <remarks>
/// The document is not touched until the user accepts, which replaces the range in one step to undo. The range is
/// marked while the card is open and moves with the user's own edits; once its text changes, the result can no longer be
/// accepted.
/// </remarks>
internal sealed class InlineAssist
{
    private readonly AppSessionBase _appSession;
    private readonly MarkdownEditor _editor;
    private readonly Canvas _overlay;
    private readonly Func<string> _documentName;
    private readonly Func<bool> _isOnGoogleDrive;
    private readonly Border _card;
    private readonly ContentControl _body;
    private readonly TextBox _input;
    private readonly ListBox _commandList;
    private readonly TextBlock _modelLabel;
    private readonly StackPanel _promptPanel;
    private IReadOnlyList<AssistCommand> _commands = [];
    private MarkdownRangeMark? _target;
    private MarkdownRangeMark? _strike;
    private string _passage = string.Empty;
    private (string Instruction, string? ModelId)? _lastRequest;
    private CancellationTokenSource? _running;
    private Button? _acceptButton;
    private int? _noticeOffset;
    private bool _touch;
    private readonly TextBlock _promptHint;

    public InlineAssist(AppSessionBase appSession, MarkdownEditor editor, Canvas overlay, Func<string> documentName, Func<bool>? isOnGoogleDrive = null)
    {
        _appSession = appSession;
        _editor = editor;
        _overlay = overlay;
        _documentName = documentName;
        _isOnGoogleDrive = isOnGoogleDrive ?? (() => false);

        _input = LocBindings.Bind(new TextBox(), TextBox.PlaceholderTextProperty, nameof(Strings.Inline_Placeholder));
        _input.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty)
            {
                FilterCommands();
            }
        };
        _input.AddHandler(InputElement.KeyDownEvent, OnInputKeyDown, RoutingStrategies.Tunnel);
        _commandList = new ListBox { MaxHeight = 220, FontSize = 13 };
        _commandList.DoubleTapped += (_, _) => RunSelectedOrTyped();
        // A finger has no double tap to spare for this, and the list is short: one tap runs the command.
        _commandList.Tapped += (_, _) =>
        {
            if (_touch)
            {
                RunSelectedOrTyped();
            }
        };
        _modelLabel = AppTheme.Secondary(new TextBlock { FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis });
        _body = new ContentControl();
        _promptHint = Hint(nameof(Strings.Inline_PromptHint));
        // Built once: the input keeps what was typed while the card shows the model's answer, and moves back after.
        _promptPanel = new StackPanel
        {
            Spacing = 6,
            Children = { _input, _commandList, _promptHint },
        };

        _card = ProposalStyle.Card(new StackPanel { Spacing = 6, Children = { _body, _modelLabel } }, ProposalStyle.TargetBackground);
        _card.IsVisible = false;
        // One width for every step, so the card does not jump as it goes from the prompt to the answer; Place keeps it
        // within the editor when the editor is narrower.
        _card.MinWidth = CardWidth;
        _card.AddHandler(InputElement.KeyDownEvent, OnCardKeyDown, RoutingStrategies.Tunnel);
        overlay.Children.Add(_card);

        editor.ViewChanged += (_, _) => Place();
        overlay.SizeChanged += (_, _) => Place();
        // The card's height decides whether it fits below the text, and is known only once it is laid out.
        _card.SizeChanged += (_, _) => Place();
        editor.PropertyChanged += (_, e) =>
        {
            if (e.Property == MarkdownEditor.MarkdownProperty && IsOpen)
            {
                OnTextChanged();
            }
        };
        editor.AddHandler(InputElement.KeyDownEvent, OnEditorKeyDown, RoutingStrategies.Tunnel);
    }

    public bool IsOpen => _card.IsVisible;

    /// <summary>Raised after a result was accepted, with the range its text now takes in the document.</summary>
    public event EventHandler<(int Start, int Length)>? Applied;

    /// <summary>The text that would replace the range, once the model has answered.</summary>
    internal string? Result { get; private set; }

    /// <summary>The model's request in progress, which tests wait for.</summary>
    internal Task? Running { get; private set; }

    internal TextBox Input => _input;

    /// <summary>The card and the canvas it floats on, for tests of where it goes.</summary>
    internal (Control Card, Control Overlay) Layout => (_card, _overlay);

    internal IReadOnlyList<AssistCommand> CommandMatches() => [.. _commandList.Items.OfType<CommandItem>().Select(i => i.Command)];

    /// <summary>
    /// Opens the card for the selection, or for the paragraph at the caret. Returns whether there was text to work on;
    /// without any, the card says how to choose some.
    /// </summary>
    /// <param name="touch">
    /// Whether it was opened by touch: the card then leaves out the hints about keys, and one tap on a command runs it.
    /// </param>
    public bool Open(bool touch = false)
    {
        Close();
        _touch = touch;
        _promptHint.IsVisible = !touch;
        // A document shown to read only cannot take a rewrite.
        if (_editor.IsReadOnly)
        {
            return false;
        }
        var text = _editor.Markdown ?? string.Empty;
        if (InlineEdit.Target(text, _editor.SelectionStart, _editor.SelectionLength, _editor.CaretOffset) is not { } target)
        {
            ShowNothingToEdit(Math.Clamp(_editor.CaretOffset, 0, text.Length));
            return false;
        }
        _target = _editor.AddMark(target.Start, target.Length, MarkdownRangeMarkStyle.Background, ProposalStyle.TargetBackground, this);
        _commands = CommandLibrary.All(_appSession.Settings);
        _input.Text = string.Empty;
        FilterCommands();
        ShowPrompt();
        _card.IsVisible = true;
        Place();
        FocusLater(_input);
        return true;
    }

    /// <summary>Closes the card, stopping the model and leaving the document as it is.</summary>
    public void Close()
    {
        _running?.Cancel();
        _running = null;
        Result = null;
        _lastRequest = null;
        _editor.ClearMarks(this);
        _target = null;
        _strike = null;
        _noticeOffset = null;
        if (_card.IsVisible)
        {
            _card.IsVisible = false;
            _editor.Focus();
        }
    }

    /// <summary>Runs an instruction on the range, on the command's model or else the default model.</summary>
    internal Task RunAsync(string instruction, string? modelId)
    {
        _lastRequest = (instruction, modelId);
        Running = RunCoreAsync(instruction, modelId);
        return Running;
    }

    /// <summary>Replaces the range with the result, as one step to undo.</summary>
    internal void Accept()
    {
        if (Result is not { } replacement || !IsApplicable())
        {
            return;
        }
        var (start, length) = (_target!.Start, _target.Length);
        Close();
        _editor.Replace(start, length, replacement);
        Applied?.Invoke(this, (start, replacement.Length));
        _editor.Select(start + replacement.Length, 0);
        _editor.Focus();
    }

    /// <summary>Tells the user once that a Google Drive document's text goes to their model, as the chat does.</summary>
    private void NoteAiOnDriveDocument()
    {
        if (_isOnGoogleDrive() && _editor.FindDialogHost() is { } owner)
        {
            _appSession.NoteAiOnDriveDocument(owner);
        }
    }

    private async Task RunCoreAsync(string instruction, string? modelId)
    {
        if (_running is not null)
        {
            await _running.CancelAsync();
        }
        if (_target is null || _target.IsRemoved)
        {
            Close();
            return;
        }
        if (_appSession.Settings.ModelOrDefault(modelId) is not { } model)
        {
            ShowNoModel();
            return;
        }
        if (_strike is not null)
        {
            _editor.RemoveMark(_strike);
            _strike = null;
        }
        Result = null;
        _passage = (_editor.Markdown ?? string.Empty).Substring(_target.Start, _target.Length);
        _modelLabel.Text = model.Name;
        var running = new CancellationTokenSource();
        _running = running;
        var stream = new SelectableTextBlock { TextWrapping = TextWrapping.Wrap, FontFamily = _editor.CodeFontFamily, Text = "…" };
        var stop = new IconButton(AppIcons.Square, nameof(Strings.Action_Stop));
        stop.Click += (_, _) => Close();
        _body.Content = new StackPanel
        {
            Spacing = 6,
            Children = { Framed(stream, ProposalStyle.AddedBackground), Buttons(stop), Hint(nameof(Strings.Inline_StopHint)) },
        };
        FocusLater(stop);
        Place();

        var reply = new StringBuilder();
        try
        {
            using var client = await _appSession.ConnectAsync(model);
            var messages = InlineEdit.Request(instruction, _passage, _documentName());
            NoteAiOnDriveDocument();
            await foreach (var update in client.GetStreamingResponseAsync(messages, new ChatOptions(), running.Token))
            {
                reply.Append(update.Text);
                if (reply.Length > 0)
                {
                    stream.Text = reply.ToString();
                }
                Place();
            }
        }
        catch (OperationCanceledException) when (running.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex) when (ex is ClientResultException or HttpRequestException or InvalidOperationException
            or NotSupportedException or IOException or TaskCanceledException)
        {
            if (_running == running)
            {
                ShowError(ex.Message);
            }
            return;
        }
        if (_running != running)
        {
            return;
        }
        _running = null;
        if (reply.ToString().Trim().Length == 0)
        {
            ShowError(Loc.T(nameof(Strings.Inline_NoText)));
            return;
        }
        ShowResult(InlineEdit.Replacement(_passage, reply.ToString()));
    }

    private void ShowPrompt()
    {
        var model = _appSession.Settings.DefaultModel;
        _modelLabel.Text = model is null ? Loc.T(nameof(Strings.Inline_NoModel)) : model.Name;
        _body.Content = _promptPanel;
    }

    private void ShowResult(string replacement)
    {
        Result = replacement;
        if (_target is { IsRemoved: false } target)
        {
            _strike = _editor.AddMark(target.Start, target.Length, MarkdownRangeMarkStyle.Strikethrough, ProposalStyle.RemovedLine, this);
        }
        var accept = EditReview.AcceptLook(new IconButton(AppIcons.Check, nameof(Strings.Action_Accept)));
        ToolTip.SetShowOnDisabled(accept, true);
        accept.Click += (_, _) => Accept();
        var retry = new IconButton(AppIcons.RotateCcw, nameof(Strings.Action_TryAgain));
        retry.Click += (_, _) => Retry();
        var discard = new IconButton(AppIcons.X, nameof(Strings.Action_Discard));
        discard.Click += (_, _) => Close();
        _acceptButton = accept;
        Control text = replacement.Length == 0
            ? AppTheme.Secondary(new TextBlock { Text = Loc.T(nameof(Strings.Review_DeleteMarked)), FontStyle = FontStyle.Italic })
            : new ScrollViewer
            {
                MaxHeight = 240,
                Content = new SelectableTextBlock { Text = replacement, TextWrapping = TextWrapping.Wrap, FontFamily = _editor.CodeFontFamily },
            };
        _body.Content = new StackPanel
        {
            Spacing = 6,
            Children = { Framed(text, ProposalStyle.AddedBackground), Buttons(accept, retry, discard), Hint(nameof(Strings.Inline_ResultHint)) },
        };
        UpdateAccept();
        FocusLater(accept);
        Place();
    }

    private void ShowError(string message)
    {
        _running = null;
        var retry = new IconButton(AppIcons.RotateCcw, nameof(Strings.Action_TryAgain));
        retry.Click += (_, _) => Retry();
        var close = new IconButton(AppIcons.X, nameof(Strings.Action_Close));
        close.Click += (_, _) => Close();
        _body.Content = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                AppTheme.Bind(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, MaxWidth = 480 }, TextBlock.ForegroundProperty, AppTheme.ErrorText),
                Buttons(retry, close),
            },
        };
        FocusLater(retry);
        Place();
    }

    private void ShowNothingToEdit(int caret)
    {
        _noticeOffset = caret;
        var close = new IconButton(AppIcons.X, nameof(Strings.Action_Close));
        close.Click += (_, _) => Close();
        _modelLabel.Text = string.Empty;
        _body.Content = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new TextBlock { Text = Loc.T(nameof(Strings.Inline_NothingToEdit)), TextWrapping = TextWrapping.Wrap },
                Buttons(close),
            },
        };
        _card.IsVisible = true;
        FocusLater(close);
        Place();
    }

    private void ShowNoModel()
    {
        // The card's one way forward keeps its words.
        var settings = new Button { Content = Loc.T(nameof(Strings.Action_OpenSettings)), Padding = new Thickness(10, 2) };
        settings.Classes.Add("accent");
        settings.Click += (_, _) =>
        {
            Close();
            _appSession.ShowSettings(_editor.FindDialogHost(), SettingsPage.Models);
        };
        var close = new IconButton(AppIcons.X, nameof(Strings.Action_Close));
        close.Click += (_, _) => Close();
        _body.Content = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new TextBlock { Text = Loc.T(nameof(Strings.Inline_ConnectModel)), TextWrapping = TextWrapping.Wrap },
                Buttons(settings, close),
            },
        };
        FocusLater(settings);
        Place();
    }

    private void Retry()
    {
        if (_lastRequest is { } request)
        {
            _ = RunAsync(request.Instruction, request.ModelId);
        }
    }

    private void FilterCommands()
    {
        var matches = CommandLibrary.Match(_commands, _input.Text);
        var models = _appSession.Settings;
        _commandList.ItemsSource = matches.Select(c => new CommandItem(c, c.ModelId is null ? null : models.ModelOrDefault(c.ModelId)?.Name)).ToList();
        _commandList.SelectedIndex = matches.Count > 0 ? 0 : -1;
        _commandList.IsVisible = matches.Count > 0;
    }

    private void RunSelectedOrTyped()
    {
        if (_commandList.SelectedItem is CommandItem item)
        {
            _ = RunAsync(item.Command.Prompt, item.Command.ModelId);
        }
        else if (_input.Text?.Trim() is { Length: > 0 } instruction)
        {
            _ = RunAsync(instruction, null);
        }
    }

    private void OnInputKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter:
                RunSelectedOrTyped();
                e.Handled = true;
                break;
            case Key.Down or Key.Up when _commandList.ItemCount > 0:
                var next = _commandList.SelectedIndex + (e.Key == Key.Down ? 1 : -1);
                // Moving above the first command leaves none chosen, so Enter runs the typed instruction.
                _commandList.SelectedIndex = Math.Clamp(next, -1, _commandList.ItemCount - 1);
                if (_commandList.SelectedItem is { } selected)
                {
                    _commandList.ScrollIntoView(selected);
                }
                e.Handled = true;
                break;
        }
    }

    private void OnCardKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
        else if (Result is not null && e.KeyModifiers == KeyModifiers.None && e.Key is Key.Enter or Key.Tab)
        {
            Accept();
            e.Handled = true;
        }
    }

    private void OnEditorKeyDown(object? sender, KeyEventArgs e)
    {
        if (IsOpen && e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    private void OnTextChanged()
    {
        if (_target is null || _target.IsRemoved)
        {
            // The user deleted the text the command was for.
            Close();
            return;
        }
        UpdateAccept();
        Place();
    }

    private bool IsApplicable()
    {
        var text = _editor.Markdown ?? string.Empty;
        return _target is { IsRemoved: false } target
            && target.Length == _passage.Length
            && target.Start + target.Length <= text.Length
            && text.AsSpan(target.Start, target.Length).SequenceEqual(_passage);
    }

    private void UpdateAccept()
    {
        if (_acceptButton is { } accept && Result is not null)
        {
            accept.IsEnabled = IsApplicable();
            ToolTip.SetTip(accept, Loc.T(accept.IsEnabled ? nameof(Strings.Action_Accept) : nameof(Strings.Inline_TextChanged)));
        }
    }

    /// <summary>How wide the card is when the editor has room for it.</summary>
    private const double CardWidth = 340;

    /// <summary>The space kept between the card and the editor's edges.</summary>
    private const double CardMargin = 4;

    /// <summary>Puts the card under the range, keeping it inside the editor when the range is out of view.</summary>
    private void Place()
    {
        (int Start, int Length) range;
        if (_target is { IsRemoved: false } target)
        {
            range = (target.Start, target.Length);
        }
        else if (_noticeOffset is { } offset)
        {
            range = (offset, 0);
        }
        else
        {
            return;
        }
        if (!IsOpen)
        {
            return;
        }
        // The card stays inside the editor, narrowing when the editor is narrower than the card would be.
        var width = _overlay.Bounds.Width;
        var room = Math.Max(0, width - 2 * CardMargin);
        _card.MinWidth = Math.Min(CardWidth, room);
        _card.MaxWidth = Math.Max(_card.MinWidth, Math.Min(560, room));
        if (_editor.GetTextBounds(range.Start, range.Length) is { } bounds
            && _editor.TranslatePoint(bounds.BottomLeft, _overlay) is { } point
            && _editor.TranslatePoint(bounds.TopLeft, _overlay) is { } rangeTop)
        {
            // The card goes below the text it works on, or above it when there is no room below, so it never covers
            // that text. With no room on either side the editor scrolls the text to its top, which makes room below.
            var height = _card.Bounds.Height;
            var below = point.Y + 4;
            var above = rangeTop.Y - height - 4;
            double top;
            if (below + height <= _overlay.Bounds.Height - 8 || height <= 0)
            {
                top = below;
            }
            else if (above >= 4)
            {
                top = above;
            }
            else
            {
                if (rangeTop.Y > 8)
                {
                    _editor.ScrollToSourceOffset(range.Start);
                    return;
                }
                top = Math.Max(0, _overlay.Bounds.Height - height - 8);
            }
            var cardWidth = Math.Min(_card.MaxWidth, Math.Max(_card.MinWidth, _card.Bounds.Width));
            Canvas.SetLeft(_card, Math.Max(CardMargin, Math.Min(point.X, width - cardWidth - CardMargin)));
            Canvas.SetTop(_card, Math.Max(4, top));
        }
    }

    /// <summary>Focuses a control once it is laid out, as one just put in the card cannot take focus before.</summary>
    private static void FocusLater(Control control) =>
        Dispatcher.UIThread.Post(() => control.Focus(), DispatcherPriority.Loaded);

    private static Border Framed(Control child, IBrush background) =>
        new() { Background = background, CornerRadius = new CornerRadius(3), Padding = new Thickness(6, 4), Child = child };

    private static StackPanel Buttons(params Control[] children)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        panel.Children.AddRange(children);
        return panel;
    }

    /// <summary>A line of key hints: a key of <see cref="Strings"/>. It is left out when the card was opened by touch.</summary>
    private TextBlock Hint(string key) =>
        LocBindings.Bind(AppTheme.Secondary(new TextBlock { FontSize = 11, TextWrapping = TextWrapping.Wrap, IsVisible = !_touch }), TextBlock.TextProperty, key);

    /// <summary>Whether the card shows any hint about keys; for tests.</summary>
    internal bool ShowsKeyHints => _card.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.IsVisible && IsKeyHint(t.Text));

    private static bool IsKeyHint(string? text) =>
        text == Loc.T(nameof(Strings.Inline_PromptHint)) || text == Loc.T(nameof(Strings.Inline_StopHint)) || text == Loc.T(nameof(Strings.Inline_ResultHint));

    /// <summary>A command in the list, with the model it runs on when that is not the default.</summary>
    private sealed record CommandItem(AssistCommand Command, string? ModelName)
    {
        public override string ToString() => ModelName is null ? Command.Name : $"{Command.Name}  ·  {ModelName}";
    }
}
