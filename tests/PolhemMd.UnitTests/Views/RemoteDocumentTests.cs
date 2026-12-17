using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PolhemMd.Credentials;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class RemoteDocumentTests : IDisposable
{
    private const string Raw = "https://raw.githubusercontent.com/o/r/main/README.md";

    private const string Text =
        "# Project\n\n![logo](images/logo.png)\n\n![badge](https://user-images.githubusercontent.com/1/badge.png)\n\n" +
        "![pixel](https://tracker.test/pixel.gif)\n";

    private const string BadgeText = "# Project\n\n![CI](https://github.com/o/r/actions/workflows/ci.yml/badge.svg)\n";

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "A GitHub file page opens its file read-only in Preview Only, without changing the view mode new windows take")]
    public async Task OpensReadOnly()
    {
        var (appSession, handler) = NewAppSession();
        appSession.Settings.Mode = DocumentMode.Edit;
        var window = appSession.NewWindow();

        await appSession.OpenAddressAsync(new Uri("https://github.com/o/r/blob/main/README.md"), window.Workbench);

        Assert.Equal(new Uri(Raw), Assert.Single(handler.Requests));
        Assert.Equal(new Uri(Raw), window.Workbench.ActiveDocument.Document.Address);
        Assert.True(window.Workbench.ActiveDocument.Document.IsReadOnly);
        Assert.True(window.Workbench.ActiveDocument.Editor.IsReadOnly);
        Assert.Equal("README.md", window.Workbench.ActiveDocument.Document.DisplayName);
        Assert.Equal(DocumentMode.Read, window.Workbench.Mode);
        Assert.Equal(DocumentMode.Edit, appSession.Settings.Mode);
        Assert.False(window.Workbench.ActiveDocument.Inline.Open());

        // The same document is brought forward rather than read again.
        await appSession.OpenAddressAsync(new Uri(Raw), null);
        Assert.Single(handler.Requests);
        Assert.Single(appSession.Windows);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "While a web document downloads the preview says so, and the bar goes when it arrives")]
    public async Task LoadingBar()
    {
        var (appSession, handler) = NewAppSession();
        var arrive = new TaskCompletionSource();
        handler.Gate = arrive.Task;
        var window = appSession.NewWindow();
        window.Workbench.ActiveDocument.Viewer.ImageLoader = (_, _) => Task.FromResult<Stream?>(null);

        var opening = window.Workbench.ActiveDocument.LoadAddressAsync(new Uri(Raw));
        Assert.True(window.Workbench.ActiveDocument.ShowsLoadingBar);

        arrive.SetResult();
        await opening;
        Assert.False(window.Workbench.ActiveDocument.ShowsLoadingBar);
        Assert.Equal(new Uri(Raw), window.Workbench.ActiveDocument.Document.Address);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Images from other sites wait for the bar's button, and those of the document's own site load at once")]
    public async Task HoldsBackOtherSites()
    {
        var (appSession, _) = NewAppSession();
        var window = appSession.NewWindow();
        window.Show();
        // No image is fetched in tests; what matters is which are asked for.
        var asked = new List<Uri>();
        window.Workbench.ActiveDocument.Viewer.ImageLoader = (uri, _) =>
        {
            lock (asked)
            {
                asked.Add(uri);
            }
            return Task.FromResult<Stream?>(null);
        };
        var logo = new Uri("https://raw.githubusercontent.com/o/r/main/images/logo.png");
        await window.Workbench.ActiveDocument.LoadAddressAsync(new Uri(Raw));
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        // The viewer calls its ImageLoader on a background thread, so the request may not have been made yet.
        for (var i = 0; i < 250 && !Asked(logo); i++)
        {
            await Task.Delay(20);
            Dispatcher.UIThread.RunJobs();
        }
        Dispatcher.UIThread.RunJobs();

        Assert.NotNull(window.Workbench.ActiveDocument.Viewer.ImageRequestFilter);
        Assert.Equal([new Uri("https://tracker.test/pixel.gif")], window.Workbench.ActiveDocument.Viewer.HeldBackImages);
        Assert.True(window.Workbench.ActiveDocument.ShowsImagesBar);
        lock (asked)
        {
            Assert.Contains(logo, asked);
            Assert.DoesNotContain(new Uri("https://tracker.test/pixel.gif"), asked);
        }

        window.Workbench.ActiveDocument.LoadHeldBackImages();
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(window.Workbench.ActiveDocument.Viewer.HeldBackImages);
        Assert.False(window.Workbench.ActiveDocument.ShowsImagesBar);
        window.Close();

        bool Asked(Uri uri)
        {
            lock (asked)
            {
                return asked.Contains(uri);
            }
        }
    }

    [AvaloniaFact(DisplayName = "With the setting on, images from other sites load without the bar")]
    public async Task LoadsWithSetting()
    {
        var (appSession, _) = NewAppSession();
        appSession.Settings.LoadRemoteImages = true;
        var window = appSession.NewWindow();
        window.Show();
        window.Workbench.ActiveDocument.Viewer.ImageLoader = (_, _) => Task.FromResult<Stream?>(null);

        await window.Workbench.ActiveDocument.LoadAddressAsync(new Uri(Raw));
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(window.Workbench.ActiveDocument.Viewer.HeldBackImages);
        Assert.False(window.Workbench.ActiveDocument.ShowsImagesBar);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Images from a trusted site load without the bar")]
    public async Task LoadsFromTrustedSite()
    {
        var (appSession, _) = NewAppSession();
        appSession.Settings.TrustedImageSites = ["Tracker.test"];
        var window = appSession.NewWindow();
        window.Show();
        window.Workbench.ActiveDocument.Viewer.ImageLoader = (_, _) => Task.FromResult<Stream?>(null);

        await window.Workbench.ActiveDocument.LoadAddressAsync(new Uri(Raw));
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(window.Workbench.ActiveDocument.Viewer.HeldBackImages);
        Assert.False(window.Workbench.ActiveDocument.ShowsImagesBar);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The bar's Always Load button trusts the sites it names and keeps them, so the next document loads their images at once")]
    public async Task TrustsHeldBackSites()
    {
        var (appSession, _) = NewAppSession();
        var window = appSession.NewWindow();
        window.Show();
        window.Workbench.ActiveDocument.Viewer.ImageLoader = (_, _) => Task.FromResult<Stream?>(null);
        await window.Workbench.ActiveDocument.LoadAddressAsync(new Uri(Raw));
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.Workbench.ActiveDocument.ShowsImagesBar);

        window.Workbench.ActiveDocument.TrustHeldBackImageSites();
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(window.Workbench.ActiveDocument.Viewer.HeldBackImages);
        Assert.False(window.Workbench.ActiveDocument.ShowsImagesBar);
        Assert.Equal(["tracker.test"], appSession.Settings.TrustedImageSites);
        Assert.Equal(["tracker.test"], new SettingsStore(Path.Combine(_temp.Path, "settings.json")).Load().TrustedImageSites);
        window.Close();

        var next = appSession.NewWindow();
        next.Show();
        next.Workbench.ActiveDocument.Viewer.ImageLoader = (_, _) => Task.FromResult<Stream?>(null);
        await next.Workbench.ActiveDocument.LoadAddressAsync(new Uri(Raw));
        Dispatcher.UIThread.RunJobs();
        Assert.False(next.Workbench.ActiveDocument.ShowsImagesBar);
        next.Close();
    }

    [AvaloniaFact(DisplayName = "An address that cannot be read leaves the window as it was")]
    public async Task Missing()
    {
        var (appSession, _) = NewAppSession();
        var window = appSession.NewWindow();
        window.Show();

        var opening = window.Workbench.ActiveDocument.LoadAddressAsync(new Uri("https://example.com/missing.md"));
        Dispatcher.UIThread.RunJobs();
        foreach (var dialog in appSession.Windows.SelectMany(w => w.OwnedWindows).ToList())
        {
            dialog.Close();
        }
        await opening;

        Assert.True(window.Workbench.ActiveDocument.IsBlank);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The AI is not offered the tool that proposes edits for a document shown to read only")]
    public async Task NoEditsForReadOnly()
    {
        var (appSession, _) = NewAppSession();
        var model = new ScriptedChatClient(ScriptedChatClient.Text("It is a README."));
        appSession.Settings.Models = [new ModelSettings { Name = "Test", BaseUrl = "http://localhost:1/v1", ModelName = "test" }];
        appSession.CreateChatClient = (_, _) => model;
        var window = appSession.NewWindow();
        window.Workbench.ActiveDocument.Viewer.ImageLoader = (_, _) => Task.FromResult<Stream?>(null);
        await window.Workbench.ActiveDocument.LoadAddressAsync(new Uri(Raw));
        await window.Workbench.ChatPanel.UpdateModelAsync();

        await window.Workbench.ChatPanel.Runner!.SendAsync("Shorten it");

        Assert.Contains(model.Requests[0], m => m.Text.Contains("# Project", StringComparison.Ordinal));
        Assert.DoesNotContain(model.Options[0]?.Tools ?? [], t => t.Name == PolhemMd.AI.AssistantInstructions.ProposeEditsToolName);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A dropped address opens the document, and a drop of anything else opens nothing")]
    public async Task Drops()
    {
        var (appSession, _) = NewAppSession();
        var window = appSession.NewWindow();
        window.Workbench.ActiveDocument.Viewer.ImageLoader = (_, _) => Task.FromResult<Stream?>(null);
        var address = new Avalonia.Input.DataTransfer();
        address.Add(Avalonia.Input.DataTransferItem.CreateText(Raw));
        var words = new Avalonia.Input.DataTransfer();
        words.Add(Avalonia.Input.DataTransferItem.CreateText("just some words"));

        Assert.Null(window.Workbench.OpenDropped(words));
        await window.Workbench.OpenDropped(address)!;

        Assert.Equal(new Uri(Raw), window.Workbench.ActiveDocument.Document.Address);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A link to a Markdown document on the web opens in the app, in place of a web document; other links do not")]
    public async Task Links()
    {
        var (appSession, handler) = NewAppSession();
        handler.Text("https://raw.githubusercontent.com/o/r/main/docs/guide.md", "# Guide\n");
        var window = appSession.NewWindow();
        window.Workbench.ActiveDocument.Viewer.ImageLoader = (_, _) => Task.FromResult<Stream?>(null);
        await window.Workbench.ActiveDocument.LoadAddressAsync(new Uri(Raw));

        Assert.False(window.Workbench.ActiveDocument.TryOpenLink(new Uri("https://example.com/page.html"), out _));
        Assert.True(window.Workbench.ActiveDocument.TryOpenLink(new Uri("https://raw.githubusercontent.com/o/r/main/docs/guide.md"), out var web));
        await web;

        Assert.Equal("guide.md", window.Workbench.ActiveDocument.Document.DisplayName);
        Assert.Single(appSession.Windows);

        var local = _temp.File("local.md", "# Local\n");
        Assert.True(window.Workbench.ActiveDocument.TryOpenLink(new Uri(local), out var file));
        await file;
        Assert.Contains(appSession.Windows, w => w.Workbench.ActiveDocument.DocumentPath == Path.GetFullPath(local));
        foreach (var open in appSession.Windows.ToList())
        {
            open.Close();
        }
    }

    [AvaloniaFact(DisplayName = "A file's links to the files beside it are links that open Markdown in the app, and other local files are not run")]
    public async Task LocalLinks()
    {
        var (appSession, _) = NewAppSession();
        var path = _temp.File("notes.md", "[Guide](guide.md)\n");
        var guide = _temp.File("guide.md", "# Guide\n");
        var script = _temp.File("run.command", "echo hi\n");
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);

        Assert.Contains("file", window.Workbench.ActiveDocument.Viewer.Options!.AllowedLinkSchemes);

        var run = new Polhem.Markdown.Avalonia.MarkdownLinkActivatedEventArgs(new Uri(script));
        window.Workbench.ActiveDocument.Viewer.RaiseEvent(run);
        Assert.True(run.Handled);
        Assert.Single(appSession.Windows);

        var follow = new Polhem.Markdown.Avalonia.MarkdownLinkActivatedEventArgs(new Uri(guide));
        window.Workbench.ActiveDocument.Viewer.RaiseEvent(follow);
        Assert.True(follow.Handled);
        for (var i = 0; i < 20 && appSession.Windows.All(w => w.Workbench.ActiveDocument.DocumentPath != Path.GetFullPath(guide)); i++)
        {
            await Task.Delay(20);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }
        Assert.Contains(appSession.Windows, w => w.Workbench.ActiveDocument.DocumentPath == Path.GetFullPath(guide));
        foreach (var open in appSession.Windows.ToList())
        {
            open.Close();
        }
    }

    [AvaloniaFact(DisplayName = "A link to a part of a file beside the document, or to a file whose name has a space, opens that file")]
    public async Task LocalLinkForms()
    {
        var (appSession, _) = NewAppSession();
        var path = _temp.File(Path.Combine("50%25 #1", "notes.md"), "notes\n");
        var guide = _temp.File(Path.Combine("50%25 #1", "My Guide.md"), "# Guide\n");
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);
        var folder = DocumentView.FolderAddress(Path.GetDirectoryName(Path.GetFullPath(path))!);
        Assert.Equal(folder, window.Workbench.ActiveDocument.Viewer.Options!.BaseUri);

        foreach (var link in new[] { "My%20Guide.md#part", "./My%20Guide.md" })
        {
            var target = new Uri(folder, link);
            Assert.Equal(Path.GetFullPath(guide), target.LocalPath);
            Assert.True(window.Workbench.ActiveDocument.TryOpenLink(target, out var opening));
            await opening;
        }
        Assert.Contains(appSession.Windows, w => w.Workbench.ActiveDocument.DocumentPath == Path.GetFullPath(guide));
        foreach (var open in appSession.Windows.ToList())
        {
            open.Close();
        }
    }

    [AvaloniaFact(DisplayName = "A file link or image on another computer is never looked at or opened")]
    public async Task ShareLinks()
    {
        var (appSession, _) = NewAppSession();
        var path = _temp.File("notes.md", "notes\n");
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);

        var share = new Uri("file://evil.example/share/x.md");
        Assert.False(window.Workbench.ActiveDocument.TryOpenLink(share, out _));
        var folder = DocumentView.FolderAddress(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var escaped = new Uri(folder, "/%2Fevil.example/share/x.md");
        Documents.LocalFileTests.AssertNeverShare(escaped);
        Assert.False(window.Workbench.ActiveDocument.TryOpenLink(escaped, out _));
        var filter = window.Workbench.ActiveDocument.Viewer.ImageRequestFilter!;
        // The filter lets an image through exactly when it is on this computer.
        var image = new Uri(folder, "/%5Cevil.example/share/a.png");
        Assert.Equal(PolhemMd.Documents.LocalFile.TryGetPath(image, out _), filter(image));
        Assert.False(filter(new Uri("file://evil.example/share/a.png")));
        Assert.True(filter(new Uri(folder, "a.png")));
        Assert.True(filter(new Uri("https://example.com/a.png")));
        var click = new Polhem.Markdown.Avalonia.MarkdownLinkActivatedEventArgs(share);
        window.Workbench.ActiveDocument.Viewer.RaiseEvent(click);
        Assert.True(click.Handled);
        Assert.Single(appSession.Windows);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The address dialog takes a suggested address, refuses text that is not one, and returns the address typed")]
    public async Task Dialog()
    {
        var owner = new Avalonia.Controls.Window();
        owner.Show();

        var showing = DialogWindow.ShowAsync(owner, UrlDialog.Create(Raw));
        Dispatcher.UIThread.RunJobs();
        var dialog = Assert.Single(owner.OwnedWindows);
        var input = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(dialog).OfType<Avalonia.Controls.TextBox>().Single();
        var open = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(dialog).OfType<Avalonia.Controls.Button>().Single(b => b.IsDefault);
        Assert.Equal(Raw, input.Text);

        input.Text = "not an address";
        open.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        Assert.True(dialog.IsVisible);

        input.Text = "https://example.com/notes.md";
        open.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        Assert.Equal(new Uri("https://example.com/notes.md"), await showing);

        var cancelled = DialogWindow.ShowAsync(owner, UrlDialog.Create("words"));
        Dispatcher.UIThread.RunJobs();
        var second = Assert.Single(owner.OwnedWindows);
        Assert.Equal(string.Empty, Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(second).OfType<Avalonia.Controls.TextBox>().Single().Text);
        second.Close();
        Assert.Null(await cancelled);
        owner.Close();
    }

    [AvaloniaFact(DisplayName = "Open URL in the File menu takes the command key and L, which input methods leave alone, and asks for an address")]
    public async Task MenuOpensDialog()
    {
        var (appSession, _) = NewAppSession();
        var window = appSession.NewWindow();
        window.Show();
        var items = Flatten(Avalonia.Controls.NativeMenu.GetMenu(window)!).ToList();
        var openUrl = Assert.Single(items, i => i.Gesture == Shortcuts.Command(Avalonia.Input.Key.L));
        Assert.DoesNotContain(items, i => i.Gesture?.Key == Avalonia.Input.Key.U);

        openUrl.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();
        var dialog = Assert.Single(window.OwnedWindows);
        dialog.Close();
        Dispatcher.UIThread.RunJobs();
        await Task.Yield();

        Assert.Single(appSession.Windows);
        window.Close();
    }

    private static IEnumerable<Avalonia.Controls.NativeMenuItem> Flatten(Avalonia.Controls.NativeMenu menu) =>
        menu.Items.OfType<Avalonia.Controls.NativeMenuItem>().SelectMany(i => i.Menu is { } sub ? Flatten(sub) : [i]);

    [Fact(DisplayName = "Saved as a file, a web document becomes the user's own to change")]
    public void SaveAsFile()
    {
        var document = PolhemMd.Documents.MarkdownDocument.FromAddress(new Uri(Raw), "# Project\n");
        Assert.True(document.IsReadOnly);

        document.SaveAs(Path.Combine(_temp.Path, "README.md"));

        Assert.False(document.IsReadOnly);
        Assert.Null(document.Address);
        Assert.Equal("# Project\n", File.ReadAllText(Path.Combine(_temp.Path, "README.md")));
    }

    [AvaloniaFact(DisplayName = "The status bar shows a web document's address, a raw GitHub file's page, to open in the browser, and no address for a file")]
    public async Task ShowsWebAddress()
    {
        var (appSession, _) = NewAppSession();
        appSession.Settings.Mode = DocumentMode.Edit;
        var window = appSession.NewWindow();
        var file = _temp.File("local.md", "# Local\n");

        await appSession.OpenAddressAsync(new Uri(Raw), window.Workbench);
        Assert.Equal("https://github.com/o/r/blob/main/README.md", window.Workbench.WebAddressText);
        await window.Workbench.OpenWebAddressAsync();

        await appSession.OpenFileAsync(file, window.Workbench);
        Assert.Null(window.Workbench.WebAddressText);
        await window.Workbench.OpenWebAddressAsync();
        window.Close();
    }

    private const string Badge = "https://github.com/o/r/actions/workflows/ci.yml/badge.svg";

    private const string ShieldsBadge = "https://img.shields.io/github/actions/workflow/status/o/r/ci.yml?label=ci";

    [AvaloniaFact(DisplayName = "Where images are read as a web page reads them, a GitHub workflow badge is read from Shields.io")]
    public async Task ReadsWorkflowBadgeFromShields()
    {
        var (appSession, handler) = NewAppSession(readsImagesAsWebPage: true);
        handler.Text(ShieldsBadge, "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"1\" height=\"1\"/>", "image/svg+xml");
        var window = appSession.NewWindow();
        window.Show();

        var loader = window.Workbench.ActiveDocument.Viewer.ImageLoader;
        Assert.NotNull(loader);
        await using var badge = await loader(new Uri(Badge), CancellationToken.None);

        Assert.NotNull(badge);
        Assert.Equal(new Uri(ShieldsBadge), Assert.Single(handler.Requests));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Elsewhere the viewer reads a document's images itself, a workflow badge from GitHub")]
    public void LeavesWorkflowBadgeToViewer()
    {
        var (appSession, _) = NewAppSession();
        var window = appSession.NewWindow();
        window.Show();

        Assert.Null(window.Workbench.ActiveDocument.Viewer.ImageLoader);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A workflow badge read from Shields.io is held back with the other sites' images of a web document")]
    public async Task HoldsBackWorkflowBadgeReadElsewhere()
    {
        var (appSession, handler) = NewAppSession(readsImagesAsWebPage: true);
        handler.Text(Raw, BadgeText);
        var window = appSession.NewWindow();
        window.Show();
        await window.Workbench.ActiveDocument.LoadAddressAsync(new Uri(Raw));
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();

        // The badge is of the document's own site, and the site it is read from is not.
        Assert.False(window.Workbench.ActiveDocument.Viewer.ImageRequestFilter!(new Uri(Badge)));
        Assert.DoesNotContain(new Uri(ShieldsBadge), handler.Requests);
        // The bar names the site that would be asked.
        Assert.True(window.Workbench.ActiveDocument.ShowsImagesBar);
        Assert.Contains("img.shields.io", window.Workbench.ActiveDocument.ImagesBarText, StringComparison.Ordinal);
        Assert.DoesNotContain("github.com", window.Workbench.ActiveDocument.ImagesBarText, StringComparison.Ordinal);

        window.Workbench.ActiveDocument.LoadHeldBackImages();
        Assert.True(window.Workbench.ActiveDocument.Viewer.ImageRequestFilter!(new Uri(Badge)));
        window.Close();
    }

    private (AppSession AppSession, FakeHttpHandler Handler) NewAppSession(bool readsImagesAsWebPage = false)
    {
        var appSession = new AppSession(
            new SettingsStore(Path.Combine(_temp.Path, "settings.json")),
            Task.FromResult<ICredentialStore>(new InMemoryCredentialStore())) { ReadsImagesAsWebPage = readsImagesAsWebPage };
        var handler = new FakeHttpHandler().Text(Raw, Text);
        appSession.Http = handler.Client();
        return (appSession, handler);
    }
}
