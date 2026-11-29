using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Microsoft.Extensions.AI;
using Polhem.Chat;
using Polhem.Chat.Avalonia;
using PolhemMd.AI;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The AI chat beside a document: the user's model, the context sent with each request, and the tool through which the
/// model proposes edits. Without a model it shows how to connect one, and the rest of the window works as before.
/// </summary>
internal sealed class ChatPanel : UserControl
{
    private static readonly string[] s_contextChoices = ["Selection or document", "Whole document", "No context"];

    private readonly Workspace _workspace;
    private readonly IDocumentHost _host;
    private readonly ChatView _chat;
    private readonly ComboBox _context;
    private readonly Control _placeholder;
    private readonly TextBlock _modelName;
    private readonly ComboBox _modelChoice;
    private readonly AIFunction _proposeEdits;
    private ChatRunner? _runner;
    private (int Start, int Length)? _sentRange;
    private string? _modelId;
    private string? _chosenModelId;
    private string? _documentPath;
    private readonly TextBlock _references;
    private readonly Button _newChat;
    private bool _listingModels;

    public ChatPanel(Workspace workspace, IDocumentHost host)
    {
        _workspace = workspace;
        _host = host;
        _proposeEdits = AIFunctionFactory.Create(
            // Awaited, so the tool's result is the text for the model rather than the dispatcher's operation object.
            async ([Description("The changes, each a passage from the document and the text that replaces it.")] ProposedEdit[] edits) =>
                await Dispatcher.UIThread.InvokeAsync(() => ProposeEdits(edits)),
            AssistantInstructions.ProposeEditsToolName,
            AssistantInstructions.ProposeEditsDescription);

        // Like a status line under the prompt: the model, then what goes with the message, as plain text at the right
        // that opens its list when clicked.
        _context = StatusChoice(dim: true);
        _context.ItemsSource = s_contextChoices;
        _context.SelectedIndex = 0;
        ToolTip.SetTip(_context, "What is sent to the model with your message");
        _modelName = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 160, Margin = new Thickness(6, 0) };
        _modelChoice = StatusChoice(dim: false);
        _modelChoice.MaxWidth = 160;
        ToolTip.SetTip(_modelChoice, "The model this chat uses");
        _modelChoice.SelectionChanged += (_, _) => OnModelChosen();
        _references = AppTheme.Secondary(new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 4, 0), IsVisible = false });
        var footer = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 2,
            Children = { _modelName, _modelChoice, _context, _references },
        };

        _chat = new ChatView
        {
            PromptFooterContent = footer,
            CjkFontFamily = new FontFamily(DocumentWindow.CjkFonts),
            EmptyContent = AppTheme.Secondary(new TextBlock
            {
                Text = "Ask about the document, or ask for a change. Proposed changes show in the editor for you to accept or reject.",
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(24),
                VerticalAlignment = VerticalAlignment.Center,
            }),
        };

        var openSettings = new Button { Content = "Open Settings", HorizontalAlignment = HorizontalAlignment.Center };
        openSettings.Click += (_, _) => _workspace.ShowSettings(TopLevel.GetTopLevel(this) as Window, models: true);
        _placeholder = new StackPanel
        {
            Margin = new Thickness(24),
            Spacing = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = "AI chat", FontWeight = FontWeight.SemiBold, FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center },
                AppTheme.Secondary(new TextBlock
                {
                    Text = "Connect a model in Settings to ask questions about the document and have changes proposed. "
                        + "Use your own API key, or a local Ollama or LM Studio server.",
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Center,
                }),
                openSettings,
            },
        };

        _newChat = new Button { Content = "New Chat", Padding = new Thickness(10, 2), FontSize = 12 };
        ToolTip.SetTip(_newChat, "Clear this document's conversation");
        _newChat.Click += (_, _) => NewChat();
        var header = new DockPanel { Margin = new Thickness(12, 6, 8, 2) };
        DockPanel.SetDock(_newChat, Dock.Right);
        header.Children.Add(_newChat);
        header.Children.Add(new TextBlock { Text = "AI Chat", FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        root.Children.Add(new Panel { Children = { _chat, _placeholder } });
        Content = root;
        _ = UpdateModelAsync();
    }

    /// <summary>Whether a model is connected; without one the panel only says how to connect one.</summary>
    public bool HasModel => _runner is not null;

    internal ChatRunner? Runner => _runner;

    /// <summary>What goes with a message: the selection or document, the whole document, or nothing.</summary>
    internal ComboBox ContextChoice => _context;

    /// <summary>
    /// Shows the conversation of the document that took the window: the one kept for its file, or a new one.
    /// </summary>
    public void ShowDocument(string? path)
    {
        _runner?.Stop();
        _documentPath = path;
        if (_runner is { } previous)
        {
            _runner = NewRunner(previous.Client);
            _chat.Runner = _runner;
        }
        _newChat.IsEnabled = _runner is not null;
    }

    /// <summary>Keeps the conversation under the document's file, once it has one or after Save As gave it another.</summary>
    public void OnDocumentSaved(string path)
    {
        if (_documentPath is { } current && Workspace.PathsEqual(current, path))
        {
            return;
        }
        _documentPath = path;
        SaveHistory();
    }

    /// <summary>Shows how many other documents go with each request.</summary>
    public void ShowReferences(IReadOnlyList<string> paths)
    {
        _references.IsVisible = paths.Count > 0;
        _references.Text = paths.Count == 1 ? "+1 file" : $"+{paths.Count} files";
        ToolTip.SetTip(_references, paths.Count == 0 ? null
            : "Also sent for the model to read:\n" + string.Join("\n", paths.Select(Path.GetFileName)));
    }

    /// <summary>Clears the conversation and what was kept of it.</summary>
    internal void NewChat()
    {
        if (_runner is null)
        {
            return;
        }
        _runner.Stop();
        _runner.Conversation.Clear();
        SaveHistory();
        FocusPrompt();
    }

    /// <summary>
    /// Connects the model chosen for this chat, or the default one, keeping the conversation; or shows how to connect
    /// one. The commands are read again too.
    /// </summary>
    public async Task UpdateModelAsync()
    {
        var settings = _workspace.Settings;
        // A chat follows the default model until the user chooses one for it.
        var model = settings.ModelOrDefault(_chosenModelId);
        _modelId = model?.Id;
        ListModels(model);
        _chat.Commands = ChatCommands(settings);

        var client = model is null ? null : await _workspace.ConnectAsync(model);
        if (model is not null)
        {
            _modelName.Text = model.Name;
            ToolTip.SetTip(_modelName, $"{model.ModelName} at {model.BaseUrl}");
        }

        if (client is null)
        {
            _runner?.Stop();
            _runner = null;
            _chat.Runner = null;
        }
        else if (_runner is null)
        {
            _runner = NewRunner(client);
            _chat.Runner = _runner;
        }
        else
        {
            // The runner reads the client when a turn starts, so a turn in progress finishes on the previous one.
            _runner.Client = client;
        }
        _chat.IsVisible = _runner is not null;
        _placeholder.IsVisible = _runner is null;
        _newChat.IsEnabled = _runner is not null;
    }

    /// <summary>The model this chat uses, or <see langword="null"/> without one.</summary>
    internal string? ModelId => _modelId;

    /// <summary>Switches this chat to another model, keeping the conversation.</summary>
    internal Task UseModelAsync(string modelId)
    {
        _chosenModelId = modelId;
        return UpdateModelAsync();
    }

    private void ListModels(ModelSettings? current)
    {
        var usable = _workspace.Settings.Models.Where(m => m.IsComplete).ToList();
        _listingModels = true;
        _modelChoice.ItemsSource = usable.Select(m => m.Name).ToList();
        _modelChoice.SelectedIndex = current is null ? -1 : usable.IndexOf(current);
        _listingModels = false;
        // With one model there is nothing to choose, so its name is shown as text.
        _modelChoice.IsVisible = usable.Count > 1;
        _modelName.IsVisible = usable.Count == 1;
    }

    private void OnModelChosen()
    {
        var usable = _workspace.Settings.Models.Where(m => m.IsComplete).ToList();
        if (!_listingModels && _modelChoice.SelectedIndex >= 0 && _modelChoice.SelectedIndex < usable.Count)
        {
            _ = UseModelAsync(usable[_modelChoice.SelectedIndex].Id);
        }
    }

    /// <summary>The commands as the chat's slash commands, which put their prompt in the box; a later duplicate name is left out.</summary>
    private static List<PromptCommand> ChatCommands(AppSettings settings) =>
    [
        .. CommandLibrary.All(settings)
            .Where(c => c.SlashName.Length > 0)
            .DistinctBy(c => c.SlashName, StringComparer.Ordinal)
            .Select(c => new PromptCommand(c.SlashName, c.Prompt) { Description = c.Prompt }),
    ];

    public void FocusPrompt() => _chat.Focus();

    private ChatRunner NewRunner(IChatClient client)
    {
        var runner = new ChatRunner(client)
        {
            Options = new ChatOptions { Instructions = AssistantInstructions.Text, Tools = [_proposeEdits] },
        };
        runner.Conversation.DescribeToolCall = call =>
            call.Name == AssistantInstructions.ProposeEditsToolName ? "Proposing changes" : null;
        runner.MessageSending += OnMessageSending;
        if (_documentPath is { } path && _workspace.ChatHistory.Load(path) is { } history)
        {
            runner.Conversation.LoadHistory(history);
        }
        runner.Conversation.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ChatConversation.CurrentTurn) && runner.Conversation.CurrentTurn is null && runner == _runner)
            {
                SaveHistory();
            }
        };
        return runner;
    }

    /// <summary>A list shown as plain text, without the box a combo box usually has, for the line under the prompt.</summary>
    private static ComboBox StatusChoice(bool dim)
    {
        var choice = new ComboBox
        {
            FontSize = 12,
            MinHeight = 0,
            MinWidth = 0,
            Padding = new Thickness(6, 2, 2, 2),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        return dim ? AppTheme.Bind(choice, Avalonia.Controls.Primitives.TemplatedControl.ForegroundProperty, AppTheme.SecondaryText) : choice;
    }

    private void OnMessageSending(object? sender, MessageSendingEventArgs e)
    {
        // Regenerating and editing send the last prompt's context again, so it is added only to a new prompt.
        if (e.ReplacesLastPrompt)
        {
            return;
        }
        var selection = _host.Selection;
        switch (_context.SelectedIndex)
        {
            case 0 when selection.Length > 0:
                e.Context.Add(new PromptContext("Selection", _host.Text.Substring(selection.Start, selection.Length)));
                _sentRange = selection;
                break;
            case 0 or 1:
                e.Context.Add(new PromptContext($"Document: {_host.DocumentName}", _host.Text));
                _sentRange = null;
                break;
            default:
                _sentRange = null;
                return;
        }
        foreach (var reference in _host.ReferenceDocuments())
        {
            e.Context.Add(new PromptContext($"Reference: {reference.Name}", reference.ContextText));
        }
    }

    /// <summary>Keeps the conversation for the document's file; a document without one keeps it only in memory.</summary>
    private void SaveHistory()
    {
        if (_documentPath is not { } path || _runner is null)
        {
            return;
        }
        try
        {
            _workspace.ChatHistory.Save(path, _runner.Conversation.SaveHistory());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Losing the kept copy of a conversation is not worth interrupting the user; it stays on screen.
        }
    }

    /// <summary>Runs the model's <c>propose_edits</c> call: shows the edits it could place and tells it about the rest.</summary>
    private string ProposeEdits(IReadOnlyList<ProposedEdit> edits)
    {
        var plan = EditLocator.Locate(_host.Text, edits, _sentRange);
        _host.ShowProposedEdits(plan);
        var shown = plan.Edits.Count;
        var result = shown == 0
            ? "No edit was shown to the user."
            : $"Showed {shown} edit{(shown == 1 ? "" : "s")} in the editor; the user will accept or reject each. Do not repeat them in the reply.";
        if (plan.Problems.Count > 0)
        {
            result += " These edits could not be placed: " + string.Join(" ", plan.Problems)
                + " Call propose_edits again with corrected originals for those only.";
        }
        return result;
    }
}
