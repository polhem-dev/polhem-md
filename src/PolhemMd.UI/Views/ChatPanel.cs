using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.AI;
using Polhem.Chat;
using Polhem.Chat.Avalonia;
using PolhemMd.AI;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The AI chat beside the documents of a window: the user's model, the context sent with each request, and the tools
/// through which the model proposes edits and reads the web pages the user gives it. It shows the conversation of one
/// document at a time; each document keeps its own. Without a model it shows how to connect one, and the rest of the
/// window works as before.
/// </summary>
internal sealed class ChatPanel : UserControl
{
    private static readonly string[] s_contextChoices =
        [nameof(Strings.Context_SelectionOrDocument), nameof(Strings.Context_WholeDocument), nameof(Strings.Context_None)];

    private static readonly Geometry[] s_contextIcons = [AppIcons.TextSelect, AppIcons.FileText, AppIcons.FileX];

    private static readonly string[] s_suggestions =
        [nameof(Strings.Suggest_Summarize), nameof(Strings.Suggest_Title), nameof(Strings.Suggest_Spelling)];

    // In Read the chat only summarizes and discusses the document, so its suggestions ask for nothing to be changed.
    private static readonly string[] s_readingSuggestions =
        [nameof(Strings.Suggest_Summarize), nameof(Strings.Suggest_KeyPoints), nameof(Strings.Suggest_Takeaways)];

    private bool _reading;

    // What an empty conversation says it can do: in Edit also propose changes, in Read only talk about the document, and
    // for a document from the web, which is not changed here, talk about it and keep a copy to change.
    private readonly StackPanel _writingEmpty;
    private readonly StackPanel _readingEmpty;
    private readonly StackPanel _readOnlyEmpty;

    private readonly AppSessionBase _appSession;
    private IReadOnlyList<string> _referencePaths = [];
    private ModelSettings? _shownModel;
    private readonly Dictionary<IDocumentHost, ChatSession> _sessions = [];
    private ChatSession _session;
    private IChatClient? _client;
    private readonly ChatView _chat;
    private readonly StatusPicker _context;
    private readonly Control _placeholder;
    private readonly TextBlock _modelName;
    private readonly StatusPicker _modelChoice;
    private int _connection;
    private string? _modelId;
    private string? _chosenModelId;
    private readonly Control _references;
    private readonly TextBlock _referenceCount;
    private readonly IconButton _newChat;
    private bool _listingModels;

    /// <param name="appSession">The app's settings and services.</param>
    /// <param name="host">The document the chat is about first.</param>
    /// <param name="closes">
    /// Whether the panel closes rather than hides at the side, as it does over a single-view page: its button is then an X.
    /// </param>
    public ChatPanel(AppSessionBase appSession, IDocumentHost host, bool closes = false)
    {
        _appSession = appSession;
        _session = Session(host);

        // Like a status line under the prompt: the model, then what goes with the message, as plain text at the right
        // that opens its list when clicked.
        // What goes with the message is shown as an icon, the words being in its tooltip, so the footer stays short.
        _context = AppTheme.Bind(new StatusPicker { Items = Texts(s_contextChoices), Icons = s_contextIcons, SelectedIndex = 0 }, TemplatedControl.ForegroundProperty, AppTheme.SecondaryText);
        _context.SelectionChanged += (_, _) => ShowContextTip();
        _modelName = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 160, Margin = new Thickness(6, 0) };
        _modelChoice = new StatusPicker { MaxWidth = 160 };
        LocBindings.Bind(_modelChoice, ToolTip.TipProperty, nameof(Strings.Chat_ModelTip));
        _modelChoice.SelectionChanged += (_, _) => OnModelChosen();
        _referenceCount = AppTheme.Secondary(new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
        var clip = AppTheme.Bind(new IconGlyph(AppIcons.Paperclip, 13) { VerticalAlignment = VerticalAlignment.Center }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        _references = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 3,
            Margin = new Thickness(2, 0, 6, 0),
            IsVisible = false,
            Background = Brushes.Transparent,
            Children = { clip, _referenceCount },
        };
        var footer = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 2,
            Children = { _modelName, _modelChoice, _context, _references },
        };

        // Neither the conversation nor the hint to connect a model shows until the model's key is read: reading it can
        // wait on a Keychain prompt, and showing both meanwhile drew one over the other.
        _writingEmpty = EmptyState(AppIcons.Sparkles, nameof(Strings.Chat_EmptyTitle), nameof(Strings.Chat_EmptyText));
        _readingEmpty = EmptyState(AppIcons.Sparkles, nameof(Strings.Chat_EmptyTitle), nameof(Strings.Chat_EmptyReadingText));
        _readOnlyEmpty = EmptyState(AppIcons.Sparkles, nameof(Strings.Chat_EmptyTitle), nameof(Strings.Chat_EmptyReadOnlyText));
        _chat = new ChatView
        {
            IsVisible = false,
            AllowsAttachments = true,
            PromptFooterContent = footer,
            EmptyContent = _writingEmpty,
        };

        // Without a model the panel's one way forward keeps its words.
        var openSettings = LocBindings.Bind(new Button { HorizontalAlignment = HorizontalAlignment.Center }, ContentProperty, nameof(Strings.Action_OpenSettings));
        openSettings.Classes.Add("accent");
        openSettings.Click += (_, _) => _appSession.ShowSettings(this.FindDialogHost(), SettingsPage.Models);
        var noModel = EmptyState(AppIcons.Sparkles, nameof(Strings.Chat_ConnectTitle), nameof(Strings.Chat_ConnectText));
        noModel.Children.Add(new Border { Height = AppTheme.Space1 });
        noModel.Children.Add(openSettings);
        noModel.IsVisible = false;
        _placeholder = noModel;

        _newChat = new IconButton(AppIcons.SquarePen, nameof(Strings.Chat_NewChat));
        _newChat.Click += (_, _) => NewChat();
        var hide = closes
            ? new IconButton(AppIcons.X, nameof(Strings.Action_Close), Shortcuts.ToggleChat)
            : new IconButton(AppIcons.PanelRightClose, nameof(Strings.Chat_Hide), Shortcuts.ToggleChat);
        hide.Click += (_, _) => HideRequested?.Invoke(this, EventArgs.Empty);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Children = { _newChat, hide } };
        var header = new DockPanel { Margin = new Thickness(AppTheme.Space3, AppTheme.Space1, AppTheme.Space1, AppTheme.Space1), Height = 32 };
        DockPanel.SetDock(actions, Dock.Right);
        header.Children.Add(actions);
        header.Children.Add(LocBindings.Bind(
            AppTheme.Secondary(new TextBlock { FontSize = 11, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center }),
            TextBlock.TextProperty,
            nameof(Strings.Chat_Title)));
        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        root.Children.Add(new Panel { Children = { _chat, _placeholder } });
        Content = root;
        // The chat view's own texts, the suggestions and the texts set in code follow the interface language.
        Loc.Follow(this, () =>
        {
            _chat.Strings = PackageTexts.Chat();
            _chat.CjkFontFamily = AppFonts.Cjk(Loc.Culture);
            _chat.Suggestions = Texts(_reading ? s_readingSuggestions : s_suggestions);
            _context.Items = Texts(s_contextChoices);
            ShowContextTip();
            ShowReferences(_referencePaths);
            ShowModelTip();
            // A model this computer cannot run is marked in the interface language.
            var model = _appSession.Settings.ModelOrDefault(_chosenModelId);
            ListModels(model);
            if (model is not null)
            {
                _modelName.Text = Label(model);
            }
        });
        _ = UpdateModelAsync();
    }

    private static List<string> Texts(IEnumerable<string> keys) => [.. keys.Select(Loc.T)];

    private void ShowContextTip()
    {
        var tip = Loc.F(nameof(Strings.Chat_ContextTip), _context.SelectedText);
        ToolTip.SetTip(_context, tip);
        AutomationProperties.SetName(_context, tip);
    }

    private void ShowModelTip()
    {
        if (_shownModel is { } model)
        {
            ToolTip.SetTip(_modelName, Loc.F(nameof(Strings.Chat_ModelAt), model.ModelName, model.BaseUrl));
        }
    }

    /// <summary>Whether a model is connected; without one the panel only says how to connect one.</summary>
    public bool HasModel => _client is not null;

    /// <summary>Whether the conversation shows; for tests.</summary>
    internal bool ShowsConversation => _chat.IsVisible;

    /// <summary>Whether the hint to connect a model shows; for tests.</summary>
    internal bool ShowsConnectHint => _placeholder.IsVisible;

    /// <summary>The conversation shown.</summary>
    internal ChatRunner? Runner => _session.Runner;

    /// <summary>The conversation of <paramref name="host"/>, whether shown or not; for tests.</summary>
    internal ChatRunner? RunnerOf(IDocumentHost host) => _sessions.TryGetValue(host, out var session) ? session.Runner : null;

    /// <summary>What goes with a message: the selection or document, the whole document, or nothing.</summary>
    internal StatusPicker ContextChoice => _context;

    /// <summary>The user asked to hide the panel.</summary>
    public event EventHandler? HideRequested;

    /// <summary>
    /// Offers the suggestions for reading the document shown, in Read or when it cannot be changed here, or for writing
    /// it, in Edit, with what an empty conversation says it can do. Called when the mode, the tab or its document changes.
    /// </summary>
    public void ShowHints()
    {
        var host = _session.Host;
        _reading = host.IsReading || host.IsReadOnly;
        _chat.Suggestions = Texts(_reading ? s_readingSuggestions : s_suggestions);
        if (host.IsReadOnly)
        {
            _chat.EmptyContent = _readOnlyEmpty;
        }
        else
        {
            _chat.EmptyContent = host.IsReading ? _readingEmpty : _writingEmpty;
        }
    }

    /// <summary>The line under an empty conversation's title; for tests.</summary>
    internal string? EmptyText => ((_chat.EmptyContent as StackPanel)?.Children[2] as TextBlock)?.Text;

    /// <summary>The suggestions offered while the conversation is empty; for tests.</summary>
    internal IEnumerable<string>? Suggestions => _chat.Suggestions;

    /// <summary>Shows the conversation of <paramref name="host"/>. A reply in another conversation goes on meanwhile.</summary>
    public void Show(IDocumentHost host)
    {
        _session = Session(host);
        _chat.Runner = _session.Runner;
        _newChat.IsEnabled = _session.Runner is not null;
        ShowHints();
    }

    /// <summary>
    /// Starts the conversation of the document that took the place of another in <paramref name="host"/>: the one kept
    /// for its file, or a new one. The reply of the conversation it replaces stops.
    /// </summary>
    public void ShowDocument(IDocumentHost host, string? path)
    {
        var session = Session(host);
        session.Runner?.Stop();
        session.DocumentPath = path;
        session.SentRange = null;
        if (_client is { } client)
        {
            session.Runner = NewRunner(session, client);
        }
        if (session == _session)
        {
            Show(host);
        }
    }

    /// <summary>Keeps the conversation under the document's file, once it has one or after Save As gave it another.</summary>
    public void OnDocumentSaved(IDocumentHost host, string path)
    {
        var session = Session(host);
        if (session.DocumentPath is { } current && FilePaths.AreEqual(current, path))
        {
            return;
        }
        session.DocumentPath = path;
        SaveHistory(session);
        // A web document saved as a file can be changed now.
        if (session == _session)
        {
            ShowHints();
        }
    }

    /// <summary>Lets go of the conversation of a document that closed, stopping its reply.</summary>
    public void Forget(IDocumentHost host)
    {
        if (_sessions.Remove(host, out var session))
        {
            session.Runner?.Stop();
        }
    }

    /// <summary>The conversation of <paramref name="host"/>, started when it has none yet.</summary>
    private ChatSession Session(IDocumentHost host)
    {
        if (_sessions.TryGetValue(host, out var session))
        {
            return session;
        }
        session = new ChatSession(host, new WebPageTool(() => _appSession.Http));
        var asking = session;
        session.ProposeEdits = AIFunctionFactory.Create(
            // Awaited, so the tool's result is the text for the model rather than the dispatcher's operation object.
            async ([Description("The changes, each a passage from the document and the text that replaces it.")] ProposedEdit[] edits) =>
                await Dispatcher.UIThread.InvokeAsync(() => ProposeEdits(asking, edits)),
            new AIFunctionFactoryOptions
            {
                Name = AssistantInstructions.ProposeEditsToolName,
                Description = AssistantInstructions.ProposeEditsDescription,
                SerializerOptions = ToolJsonContext.ToolOptions,
            });
        if (_client is { } client)
        {
            session.Runner = NewRunner(session, client);
        }
        _sessions[host] = session;
        return session;
    }

    /// <summary>Shows how many other documents go with each request.</summary>
    public void ShowReferences(IReadOnlyList<string> paths)
    {
        _referencePaths = paths;
        _references.IsVisible = paths.Count > 0;
        _referenceCount.Text = paths.Count.ToString(Loc.Culture);
        ToolTip.SetTip(_references, paths.Count == 0 ? null
            : Loc.T(nameof(Strings.Chat_ReferencesTip)) + "\n" + string.Join("\n", paths.Select(Path.GetFileName)));
    }

    /// <summary>Clears the conversation and what was kept of it.</summary>
    internal void NewChat()
    {
        if (_session.Runner is not { } runner)
        {
            return;
        }
        runner.Stop();
        runner.Conversation.Clear();
        SaveHistory(_session);
        FocusPrompt();
    }

    /// <summary>
    /// Connects the model chosen for this chat, or the default one, keeping the conversation; or shows how to connect
    /// one. The commands are read again too.
    /// </summary>
    public Task UpdateModelAsync()
    {
        Connecting = ConnectModelAsync(++_connection);
        return Connecting;
    }

    /// <summary>The latest connection of a model, which a test awaits before it changes how clients are made.</summary>
    internal Task Connecting { get; private set; } = Task.CompletedTask;

    private async Task ConnectModelAsync(int connection)
    {
        var settings = _appSession.Settings;
        // A chat follows the default model until the user chooses one for it.
        var model = settings.ModelOrDefault(_chosenModelId);
        _modelId = model?.Id;
        ListModels(model);
        _chat.Commands = ChatCommands(settings);

        var client = model is null ? null : await _appSession.ConnectAsync(model);
        // The key is read off the UI thread, so an earlier connection can finish after a later one; only the latest counts.
        if (connection != _connection)
        {
            (client as IDisposable)?.Dispose();
            return;
        }
        if (model is not null)
        {
            _modelName.Text = Label(model);
            _shownModel = model;
            ShowModelTip();
        }

        _client = client;
        // Apple's on-device model reads fewer kinds of file than the services do; any other model gets the defaults.
        _chat.AttachmentLimits = client?.GetService<AppleModelChatClient>()?.AttachmentLimits()!;
        foreach (var session in _sessions.Values)
        {
            if (client is null)
            {
                session.Runner?.Stop();
                session.Runner = null;
            }
            else if (session.Runner is null)
            {
                session.Runner = NewRunner(session, client);
            }
            else
            {
                // The runner reads the client when a turn starts, so a turn in progress finishes on the previous one.
                session.Runner.Client = client;
            }
        }
        _chat.Runner = _session.Runner;
        _chat.IsVisible = client is not null;
        _placeholder.IsVisible = client is null;
        _newChat.IsEnabled = client is not null;
    }

    /// <summary>Whether the user can attach files to a prompt.</summary>
    internal bool AllowsAttachments => _chat.AllowsAttachments;

    /// <summary>The files the chat lets the user attach for the model in use.</summary>
    internal ChatAttachmentLimits AttachmentLimits => _chat.AttachmentLimits;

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
        var usable = _appSession.Settings.Models.Where(m => m.IsComplete).ToList();
        _listingModels = true;
        _modelChoice.Items = [.. usable.Select(Label)];
        _modelChoice.SelectedIndex = current is null ? -1 : usable.IndexOf(current);
        _listingModels = false;
        // With one model there is nothing to choose, so its name is shown as text.
        _modelChoice.IsVisible = usable.Count > 1;
        _modelName.IsVisible = usable.Count == 1;
    }

    /// <summary>
    /// A model's name as the chat shows it. Apple's on-device model, set up on another Mac or before a change of
    /// computer, is marked where it cannot run, rather than failing only once a prompt is sent.
    /// </summary>
    internal static string Label(ModelSettings model) => Label(model, AppleModelSupport.SupportedHere);

    internal static string Label(ModelSettings model, bool appleSupported) =>
        model.IsAppleOnDevice && !appleSupported ? Loc.F(nameof(Strings.Chat_ModelNotHere), model.Name) : model.Name;

    private void OnModelChosen()
    {
        var usable = _appSession.Settings.Models.Where(m => m.IsComplete).ToList();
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

    /// <summary>Puts the caret in the prompt box, once the panel is laid out after being shown.</summary>
    public void FocusPrompt() =>
        Dispatcher.UIThread.Post(
            () =>
            {
                if (_chat.GetVisualDescendants().OfType<ChatPromptBox>().FirstOrDefault() is { } prompt)
                {
                    prompt.Focus();
                }
                else
                {
                    _chat.Focus();
                }
            },
            DispatcherPriority.Loaded);

    private ChatRunner NewRunner(ChatSession session, IChatClient client)
    {
        var runner = new ChatRunner(client)
        {
            Options = Options(session, offerEdits: true, _appSession.ReadsWebPages),
            // Each prompt attaches the document again, so earlier copies go by their labels alone.
            SupersedesEarlierContext = c => IsDocumentContext(c.Label),
        };
        runner.Conversation.DescribeToolCall = DescribeToolCall;
        runner.MessageSending += (_, e) => OnMessageSending(session, runner, e);
        if (session.DocumentPath is { } path && _appSession.ChatHistory.Load(path) is { } history)
        {
            runner.Conversation.LoadHistory(history);
        }
        runner.Conversation.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ChatConversation.CurrentTurn) && runner.Conversation.CurrentTurn is null && runner == session.Runner)
            {
                SaveHistory(session);
            }
        };
        return runner;
    }

    /// <summary>The title a tool call is shown by: what it does, and for a web page its address, so the user sees what was read.</summary>
    internal static string? DescribeToolCall(FunctionCallContent call) => call.Name switch
    {
        AssistantInstructions.ProposeEditsToolName => Loc.T(nameof(Strings.Chat_ProposingChanges)),
        AssistantInstructions.ReadWebPageToolName when call.Arguments?.TryGetValue("url", out var url) == true && url is not null =>
            Loc.F(nameof(Strings.Chat_ReadingPage), url.ToString() ?? string.Empty),
        _ => null,
    };

    /// <summary>An empty panel's look: an icon, a title and a line of text, centered.</summary>
    /// <param name="icon">One of <see cref="AppIcons"/>.</param>
    /// <param name="title">A key of <see cref="Strings"/>.</param>
    /// <param name="text">A key of <see cref="Strings"/>.</param>
    private static StackPanel EmptyState(Avalonia.Media.Geometry icon, string title, string text) => new()
    {
        Margin = new Thickness(AppTheme.Space4 * 2, 0),
        Spacing = AppTheme.Space2,
        VerticalAlignment = VerticalAlignment.Center,
        Children =
        {
            AppTheme.Bind(new IconGlyph(icon, 28) { HorizontalAlignment = HorizontalAlignment.Center }, TextElement.ForegroundProperty, AppTheme.SecondaryText),
            LocBindings.Bind(new TextBlock { FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center }, TextBlock.TextProperty, title),
            LocBindings.Bind(
                AppTheme.Secondary(new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center }),
                TextBlock.TextProperty,
                text),
        },
    };

    private void OnMessageSending(ChatSession session, ChatRunner runner, MessageSendingEventArgs e)
    {
        AddContext(session, e);
        if (session.Host.IsOnGoogleDrive && this.FindDialogHost() is { } owner)
        {
            _appSession.NoteAiOnDriveDocument(owner);
        }
        // Only what the user typed counts, not the documents sent with it, so a page cannot lead to another.
        session.WebPages.Allow(runner.Conversation.Entries.OfType<UserPromptEntry>().Select(p => p.Text).Append(e.Text));
        // A document shown to read only takes no edits, and one being read in Read is only summarized and discussed, so
        // the model is not offered the tool that proposes them then.
        runner.Options = Options(session, SeesDocument(runner, e) && !session.Host.IsReadOnly && !session.Host.IsReading, _appSession.ReadsWebPages);
    }

    /// <summary>
    /// The request's options. The tool that proposes edits is offered only once the model has seen the document or a
    /// selection of it, because without the text it cannot quote the originals the edits replace; the one that reads web
    /// pages only once the user wrote an address, and never where the app cannot read them.
    /// </summary>
    private static ChatOptions Options(ChatSession session, bool offerEdits, bool readsWebPages)
    {
        List<AITool> tools = [];
        if (offerEdits)
        {
            tools.Add(session.ProposeEdits);
        }
        if (readsWebPages && session.WebPages.HasAddresses)
        {
            tools.Add(session.WebPages.Function);
        }
        var instructions = AssistantInstructions.Text;
        if (!readsWebPages)
        {
            instructions += AssistantInstructions.NoWebPagesText;
        }
        if (session.Host.IsReadOnly)
        {
            instructions += AssistantInstructions.ReadOnly(Loc.T(nameof(Strings.Menu_File)), MenuName(nameof(Strings.MenuItem_SaveAs)));
        }
        else if (session.Host.IsReading)
        {
            instructions += AssistantInstructions.Reading(Loc.T(nameof(Strings.Mode_Edit)));
        }
        return new() { Instructions = instructions, Tools = tools };
    }

    /// <summary>A menu item's name as the menu shows it, without the ellipsis that says it asks for more.</summary>
    private static string MenuName(string key) => Loc.T(key).TrimEnd('…', '.').Trim();

    /// <summary>
    /// Whether this prompt, or one before it in the conversation, carries the selection or the document. The latest
    /// prompt that carries it is sent with it in full (see <see cref="ChatRunner.SupersedesEarlierContext"/>), so the model has the
    /// text whenever this is true.
    /// </summary>
    private static bool SeesDocument(ChatRunner runner, MessageSendingEventArgs e) =>
        e.Context.Any(c => IsDocumentContext(c.Label))
        || runner.Conversation.Entries.OfType<UserPromptEntry>().Any(p => p.Context.Any(c => IsDocumentContext(c.Label)));

    /// <summary>
    /// Whether a context's label is that of the selection or the document. Labels are written in the interface language,
    /// and a kept conversation can come back after the language changed, so a label in any of the app's languages counts.
    /// </summary>
    internal static bool IsDocumentContext(string label) =>
        Loc.Languages.Select(l => CultureInfo.GetCultureInfo(l.Culture)).Any(culture =>
            label == Text(nameof(Strings.Chat_ContextSelection), culture)
            || label.StartsWith(Prefix(Text(nameof(Strings.Chat_ContextDocument), culture)), StringComparison.Ordinal));

    private static string Text(string key, CultureInfo culture) => Strings.ResourceManager.GetString(key, culture) ?? key;

    /// <summary>The part of a label's text before the value put in it.</summary>
    private static string Prefix(string format) => format[..format.IndexOf("{0}", StringComparison.Ordinal)];

    private void AddContext(ChatSession session, MessageSendingEventArgs e)
    {
        // Regenerating and editing send the last prompt's context again, so it is added only to a new prompt.
        if (e.ReplacesLastPrompt)
        {
            return;
        }
        var host = session.Host;
        var selection = host.Selection;
        switch (_context.SelectedIndex)
        {
            case 0 when selection.Length > 0:
                e.Context.Add(new PromptContext(Loc.T(nameof(Strings.Chat_ContextSelection)), host.Text.Substring(selection.Start, selection.Length)));
                session.SentRange = selection;
                break;
            case 0 or 1:
                e.Context.Add(new PromptContext(Loc.F(nameof(Strings.Chat_ContextDocument), host.DocumentName), host.Text));
                session.SentRange = null;
                break;
            default:
                session.SentRange = null;
                return;
        }
        foreach (var reference in host.ReferenceDocuments())
        {
            e.Context.Add(new PromptContext(Loc.F(nameof(Strings.Chat_ContextReference), reference.Name), reference.ContextText));
        }
    }

    /// <summary>Keeps the conversation for the document's file; a document without one keeps it only in memory.</summary>
    private void SaveHistory(ChatSession session)
    {
        if (session.DocumentPath is not { } path || session.Runner is not { } runner)
        {
            return;
        }
        try
        {
            _appSession.ChatHistory.Save(path, runner.Conversation.SaveHistory());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Losing the kept copy of a conversation is not worth interrupting the user; it stays on screen.
        }
    }

    /// <summary>
    /// Runs the model's <c>propose_edits</c> call: shows the edits it could place in the document that asked, whether
    /// shown or not, and tells the model about the rest.
    /// </summary>
    private static string ProposeEdits(ChatSession session, IReadOnlyList<ProposedEdit> edits)
    {
        var plan = EditLocator.Locate(session.Host.Text, edits, session.SentRange);
        session.Host.ShowProposedEdits(plan);
        var shown = plan.Edits.Count;
        var noun = shown == 1 ? "edit" : "edits";
        var result = shown == 0
            ? "No edit was shown to the user."
            : $"Showed {shown} {noun} in the editor; the user will accept or reject each. Do not repeat them in the reply.";
        if (plan.Problems.Count > 0)
        {
            result += " These edits could not be placed: " + string.Join(" ", plan.Problems)
                + " Call propose_edits again with corrected originals for those only.";
        }
        return result;
    }
}
