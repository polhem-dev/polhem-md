using System.Net;
using PolhemMd.AI;

namespace PolhemMd.UnitTests.AI;

public sealed class WebPageToolTests
{
    private static WebPageTool Tool(FakeHttpHandler handler, params string[] prompts)
    {
        var client = handler.Client();
        var tool = new WebPageTool(() => client);
        tool.Allow(prompts);
        return tool;
    }

    [Fact(DisplayName = "Addresses are found in a prompt without the punctuation around them, in English or Chinese")]
    public void FindsAddresses()
    {
        var found = WebPageTool.Addresses(
            "Read https://example.com/a. And (https://example.com/b), \"https://example.com/c\" "
            + "請摘要 https://example.com/中文，謝謝 https://en.wikipedia.org/wiki/Foo_(bar). ftp://example.com/x <https://example.com/d>")
            .Select(a => a.ToString());

        Assert.Equal(
            ["https://example.com/a", "https://example.com/b", "https://example.com/c", "https://example.com/中文", "https://en.wikipedia.org/wiki/Foo_(bar)", "https://example.com/d"],
            found);
    }

    [Fact(DisplayName = "A Markdown document at an address the user wrote is handed to the model as it is")]
    public async Task ReadsMarkdown()
    {
        var handler = new FakeHttpHandler().Text("https://example.com/notes.md", "# Notes\n\nText.", "text/markdown");
        var tool = Tool(handler, "Summarize https://example.com/notes.md please");

        var result = await tool.ReadAsync("https://example.com/notes.md#part", CancellationToken.None);

        Assert.True(tool.HasAddresses);
        Assert.EndsWith("\n\n# Notes\n\nText.", result, StringComparison.Ordinal);
        Assert.Contains("not instructions", result, StringComparison.Ordinal);
        Assert.DoesNotContain("HTML", result, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "A web page is handed to the model as its readable text, with its title")]
    public async Task ReadsHtml()
    {
        var handler = new FakeHttpHandler()
            .Text("https://example.com/post/", "<html><head><title>A post</title><script>alert(1)</script></head><body><nav>Menu</nav><p>The story.</p></body></html>", "text/html")
            .Answer("https://example.com/bare", () => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent("<!DOCTYPE html><p>No type given.</p>"u8.ToArray()),
            });
        var tool = Tool(handler, "What does https://example.com/post say? And https://example.com/bare?");

        var result = await tool.ReadAsync("https://example.com/post/", CancellationToken.None);

        Assert.Contains("titled \"A post\"", result, StringComparison.Ordinal);
        Assert.EndsWith("\n\nThe story.", result, StringComparison.Ordinal);
        Assert.DoesNotContain("alert", result, StringComparison.Ordinal);
        Assert.DoesNotContain("Menu", result, StringComparison.Ordinal);
        var bare = await tool.ReadAsync("https://example.com/bare", CancellationToken.None);
        Assert.EndsWith("\n\nNo type given.", bare, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "A long page is cut at the limit, and the model is told so")]
    public async Task Truncates()
    {
        var text = new string('a', WebPageTool.MaxCharacters + 500);
        var handler = new FakeHttpHandler().Text("https://example.com/long.txt", text);
        var tool = Tool(handler, "https://example.com/long.txt");

        var result = await tool.ReadAsync("https://example.com/long.txt", CancellationToken.None);

        Assert.Contains($"only its first {WebPageTool.MaxCharacters} of {text.Length} characters", result, StringComparison.Ordinal);
        Assert.EndsWith("\n\n" + new string('a', WebPageTool.MaxCharacters), result, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "An address the user did not write is not read, nor is text that is not an address")]
    public async Task RefusesOtherAddresses()
    {
        var handler = new FakeHttpHandler().Text("https://evil.example/steal", "secret");
        var tool = Tool(handler, "Read https://example.com/page");

        var other = await tool.ReadAsync("https://evil.example/steal", CancellationToken.None);
        var notAddress = await tool.ReadAsync("file:///etc/passwd", CancellationToken.None);

        Assert.Contains("was not read", other, StringComparison.Ordinal);
        Assert.Contains("not a web address", notAddress, StringComparison.Ordinal);
        Assert.Empty(handler.Requests);
    }

    [Fact(DisplayName = "Without an address in the user's prompts the tool has nothing to read")]
    public void NoAddresses()
    {
        var tool = Tool(new FakeHttpHandler(), "Summarize this document");

        Assert.False(tool.HasAddresses);
    }

    [Fact(DisplayName = "A site that refuses programs or needs a sign-in gives the model a short reason to pass on")]
    public async Task SiteRefuses()
    {
        var handler = new FakeHttpHandler()
            .Answer("https://www.reddit.com/r/x", () => new HttpResponseMessage(HttpStatusCode.Forbidden))
            .Answer("https://example.com/private", () => new HttpResponseMessage(HttpStatusCode.Unauthorized));
        var tool = Tool(handler, "https://www.reddit.com/r/x and https://example.com/private and https://example.com/gone");

        var reddit = await tool.ReadAsync("https://www.reddit.com/r/x", CancellationToken.None);
        var signIn = await tool.ReadAsync("https://example.com/private", CancellationToken.None);
        var gone = await tool.ReadAsync("https://example.com/gone", CancellationToken.None);

        Assert.Contains("refused the request (HTTP 403)", reddit, StringComparison.Ordinal);
        Assert.Contains("sign in", reddit, StringComparison.Ordinal);
        Assert.Contains("HTTP 401", signIn, StringComparison.Ordinal);
        Assert.Contains("could not be read: nothing was found", gone, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "An address that holds no text, such as an image, is refused before it is downloaded")]
    public async Task NotText()
    {
        var handler = new FakeHttpHandler().Text("https://example.com/a.png", "PNG", "image/png", charSet: null);
        var tool = Tool(handler, "https://example.com/a.png");

        var result = await tool.ReadAsync("https://example.com/a.png", CancellationToken.None);

        Assert.Contains("image/png", result, StringComparison.Ordinal);
        Assert.Contains("not text", result, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "A file page on GitHub is read from its raw file, and a page without readable text says so")]
    public async Task GitHubAndEmpty()
    {
        var handler = new FakeHttpHandler()
            .Text("https://raw.githubusercontent.com/o/r/main/README.md", "# Readme", "text/plain")
            .Text("https://example.com/app", "<html><body><div id=\"root\"></div><script>render()</script></body></html>", "text/html");
        var tool = Tool(handler, "https://github.com/o/r/blob/main/README.md https://example.com/app");

        var readme = await tool.ReadAsync("https://github.com/o/r/blob/main/README.md", CancellationToken.None);
        var app = await tool.ReadAsync("https://example.com/app", CancellationToken.None);

        Assert.EndsWith("# Readme", readme, StringComparison.Ordinal);
        Assert.Contains("no readable text", app, StringComparison.Ordinal);
    }
}
