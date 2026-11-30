using System.Text;
using HtmlAgilityPack;

namespace PolhemMd.AI;

/// <summary>
/// The readable text of a web page, for a model to read: its main content, with headings, paragraphs, list items and
/// preformatted blocks kept apart, and scripts, styles, navigation and other page furniture left out.
/// </summary>
internal static class HtmlText
{
    // Elements that never hold text a reader sees, or that hold the page's furniture rather than its content.
    private static readonly HashSet<string> s_skipped = new(StringComparer.OrdinalIgnoreCase)
    {
        "script", "style", "noscript", "template", "svg", "canvas", "iframe", "object", "embed", "head",
        "nav", "aside", "form", "button", "select", "input", "textarea", "dialog", "menu",
    };

    // The furniture a page puts around its content; inside an article or the main content they are its own header and
    // footer, which belong to it.
    private static readonly HashSet<string> s_pageFrame = new(StringComparer.OrdinalIgnoreCase) { "header", "footer" };

    private static readonly HashSet<string> s_skippedRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "navigation", "banner", "contentinfo", "complementary", "search", "menu", "menubar", "dialog",
    };

    private static readonly HashSet<string> s_blocks = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "div", "section", "article", "main", "header", "footer", "blockquote", "figure", "figcaption", "table",
        "thead", "tbody", "tfoot", "tr", "ul", "ol", "dl", "dt", "dd", "address", "details", "summary", "hr", "body",
    };

    /// <summary>The page's title, or <see langword="null"/> when it has none.</summary>
    public static string? Title(string html)
    {
        var document = Parse(html);
        var title = document.DocumentNode.SelectSingleNode("//title")?.InnerText;
        return string.IsNullOrWhiteSpace(title) ? null : Collapse(HtmlEntity.DeEntitize(title));
    }

    /// <summary>The text of the page's main content, or of its body when it marks none.</summary>
    public static string ToText(string html)
    {
        var document = Parse(html);
        var root = MainContent(document.DocumentNode);
        var writer = new Writer();
        // Whatever the page marks as its content keeps its own header and footer; the body's are the page's.
        Write(root, writer, inContent: root.Name is not ("body" or "#document"));
        return writer.ToString();
    }

    private static HtmlDocument Parse(string html)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);
        return document;
    }

    /// <summary>The main content when the page marks it, the longest article when it marks several, or the body.</summary>
    private static HtmlNode MainContent(HtmlNode document)
    {
        if ((document.SelectSingleNode("//main") ?? document.SelectSingleNode("//*[@role='main']")) is { } main)
        {
            return main;
        }
        var articles = document.SelectNodes("//article");
        if (articles is { Count: > 0 })
        {
            return articles.MaxBy(a => a.InnerText.Length)!;
        }
        return document.SelectSingleNode("//body") ?? document;
    }

    private static bool IsHidden(HtmlNode node) =>
        node.Attributes.Contains("hidden")
        || node.GetAttributeValue("aria-hidden", "") == "true"
        || s_skippedRoles.Contains(node.GetAttributeValue("role", ""))
        || node.GetAttributeValue("style", "").Replace(" ", "", StringComparison.Ordinal).Contains("display:none", StringComparison.OrdinalIgnoreCase);

    private static void Write(HtmlNode node, Writer writer, bool inContent)
    {
        foreach (var child in node.ChildNodes)
        {
            switch (child.NodeType)
            {
                case HtmlNodeType.Text:
                    writer.Text(HtmlEntity.DeEntitize(((HtmlTextNode)child).Text));
                    break;
                case HtmlNodeType.Element:
                    WriteElement(child, writer, inContent);
                    break;
                default:
                    // Comments are not part of what a reader sees.
                    break;
            }
        }
    }

    private static void WriteElement(HtmlNode element, Writer writer, bool inContent)
    {
        var name = element.Name;
        if (s_skipped.Contains(name) || (!inContent && s_pageFrame.Contains(name)) || IsHidden(element))
        {
            return;
        }
        var content = inContent || name is "main" or "article";
        switch (name)
        {
            case "br":
                writer.Line();
                return;
            case "pre":
                writer.Paragraph();
                writer.Preformatted(HtmlEntity.DeEntitize(element.InnerText));
                writer.Paragraph();
                return;
            case "img":
                return;
            case "h1" or "h2" or "h3" or "h4" or "h5" or "h6":
                writer.Paragraph();
                writer.Text(new string('#', name[1] - '0') + " ");
                Write(element, writer, content);
                writer.Paragraph();
                return;
            case "li":
                writer.Line();
                writer.Text("- ");
                Write(element, writer, content);
                writer.Line();
                return;
            case "td" or "th":
                writer.Text(" ");
                Write(element, writer, content);
                writer.Text(" ");
                return;
            default:
                break;
        }
        if (s_blocks.Contains(name))
        {
            writer.Paragraph();
            Write(element, writer, content);
            writer.Paragraph();
        }
        else
        {
            Write(element, writer, content);
        }
    }

    private static string Collapse(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Writes text with its white space collapsed, as a browser shows it, and with the breaks asked for.</summary>
    private sealed class Writer
    {
        private readonly StringBuilder _text = new();
        private bool _space;
        private int _breaks = 2;

        public void Text(string text)
        {
            foreach (var c in text)
            {
                if (char.IsWhiteSpace(c))
                {
                    _space = _breaks == 0;
                    continue;
                }
                if (_space)
                {
                    _text.Append(' ');
                    _space = false;
                }
                _text.Append(c);
                _breaks = 0;
            }
        }

        public void Preformatted(string text)
        {
            _text.Append(text.Trim('\r', '\n').ReplaceLineEndings("\n"));
            _space = false;
            _breaks = 0;
        }

        /// <summary>Ends the line, unless nothing was written on it.</summary>
        public void Line() => Break(1);

        /// <summary>Leaves an empty line after what was written.</summary>
        public void Paragraph() => Break(2);

        private void Break(int count)
        {
            _space = false;
            while (_breaks < count)
            {
                _text.Append('\n');
                _breaks++;
            }
        }

        public override string ToString() => _text.ToString().Trim();
    }
}
