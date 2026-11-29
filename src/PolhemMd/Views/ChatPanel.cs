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
using PolhemMd.Credentials;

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
    private readonly AIFunction _proposeEdits;
    private ChatRunner? _runner;
    private (int Start, int Length)? _sentRange;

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

        _context = new ComboBox { ItemsSource = s_contextChoices, SelectedIndex = 0, FontSize = 12, MinWidth = 170 };
        ToolTip.SetTip(_context, "What is sent to the model with your message");
        _modelName = new TextBlock { FontSize = 12, Opacity = 0.6, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var footer = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_context, Dock.Left);
        footer.Children.Add(_context);
        _modelName.Margin = new Thickness(8, 0, 0, 0);
        _modelName.HorizontalAlignment = HorizontalAlignment.Right;
        footer.Children.Add(_modelName);

        _chat = new ChatView
        {
            PromptFooterContent = footer,
            CjkFontFamily = new FontFamily(DocumentWindow.CjkFonts),
            EmptyContent = new TextBlock
            {
                Text = "Ask about the document, or ask for a change. Proposed changes show in the editor for you to accept or reject.",
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Opacity = 0.6,
                Margin = new Thickness(24),
                VerticalAlignment = VerticalAlignment.Center,
            },
        };

        var openSettings = new Button { Content = "Open Settings", HorizontalAlignment = HorizontalAlignment.Center };
        openSettings.Click += (_, _) => _workspace.ShowSettings(TopLevel.GetTopLevel(this) as Window);
        _placeholder = new StackPanel
        {
            Margin = new Thickness(24),
            Spacing = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = "AI chat", FontWeight = FontWeight.SemiBold, FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center },
                new TextBlock
                {
                    Text = "Connect a model in Settings to ask questions about the document and have changes proposed. "
                        + "Use your own API key, or a local Ollama or LM Studio server.",
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Center,
                    Opacity = 0.7,
                },
                openSettings,
            },
        };

        Content = new Panel { Children = { _chat, _placeholder } };
        _ = UpdateModelAsync();
    }

    /// <summary>Whether a model is connected; without one the panel only says how to connect one.</summary>
    public bool HasModel => _runner is not null;

    internal ChatRunner? Runner => _runner;

    /// <summary>Starts a new conversation, as when another document takes the window.</summary>
    public void Reset()
    {
        _runner?.Stop();
        if (_runner is { } previous)
        {
            _runner = NewRunner(previous.Client);
            _chat.Runner = _runner;
        }
    }

    /// <summary>Connects the model in the settings, keeping the conversation, or shows how to connect one.</summary>
    public async Task UpdateModelAsync()
    {
        var model = _workspace.Settings.Models.FirstOrDefault(m => m.IsComplete);
        IChatClient? client = null;
        if (model is not null)
        {
            string? key = null;
            try
            {
                key = (await _workspace.CredentialStore).Get(model.CredentialAccount);
            }
            catch (CredentialStoreException)
            {
                // Without its key the request fails with the service's own message, which the chat shows.
            }
            client = _workspace.CreateChatClient(model, key);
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
    }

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
        return runner;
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
                break;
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
