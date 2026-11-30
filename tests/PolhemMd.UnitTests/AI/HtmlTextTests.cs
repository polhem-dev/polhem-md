using PolhemMd.AI;

namespace PolhemMd.UnitTests.AI;

public sealed class HtmlTextTests
{
    [Fact(DisplayName = "A page's text keeps its headings, paragraphs, lists and code, and leaves out scripts, styles and navigation")]
    public void ReadableText()
    {
        const string html = """
            <!doctype html>
            <html><head><title> The  &amp; Title </title><style>body { color: red }</style><script>var x = 1;</script></head>
            <body>
              <header>Site name</header>
              <nav><a href="/">Home</a> <a href="/about">About</a></nav>
              <h1>Big   heading</h1>
              <p>First <b>bold</b> paragraph&nbsp;here.<br>Second line.</p>
              <ul><li>One</li><li>Two <a href="https://example.com/x">link</a></li></ul>
              <pre>  code
                indented</pre>
              <table><tr><th>A</th><td>B</td></tr></table>
              <div hidden>Hidden text</div>
              <div aria-hidden="true">Also hidden</div>
              <div style="display: none">Not shown</div>
              <div role="navigation">Menu</div>
              <img src="a.png" alt="picture"><!-- a comment -->
              <form><input value="search"></form>
              <aside>Related posts</aside>
              <footer>Copyright</footer>
            </body></html>
            """;

        var text = HtmlText.ToText(html);

        Assert.Equal(
            "# Big heading\n\nFirst bold paragraph here.\nSecond line.\n\n- One\n- Two link\n\n  code\n    indented\n\nA B",
            text);
        Assert.Equal("The & Title", HtmlText.Title(html));
    }

    [Fact(DisplayName = "A page's main content is read without the rest, keeping its own header")]
    public void MainContent()
    {
        var text = HtmlText.ToText("<body><div>Menu</div><main><header>Article title</header><p>Body text.</p><footer>Byline</footer></main><div>Sidebar</div></body>");

        Assert.Equal("Article title\n\nBody text.\n\nByline", text);
    }

    [Fact(DisplayName = "Of several articles the longest is read, and content marked by its role counts as main")]
    public void ArticlesAndRole()
    {
        Assert.Equal("The long article text.", HtmlText.ToText("<body><article>Short.</article><article>The long article text.</article></body>"));
        Assert.Equal("Main text.", HtmlText.ToText("<body><div>Menu</div><div role=\"main\"><p>Main text.</p></div></body>"));
    }

    [Fact(DisplayName = "A fragment without a body is read too, and a page without a title has none")]
    public void Fragment()
    {
        Assert.Equal("Just text.", HtmlText.ToText("<p>Just text.</p>"));
        Assert.Null(HtmlText.Title("<p>Just text.</p>"));
        Assert.Equal("## Sub", HtmlText.ToText("<h2>Sub</h2>"));
    }
}
