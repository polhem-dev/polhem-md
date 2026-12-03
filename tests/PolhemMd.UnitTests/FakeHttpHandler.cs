using System.Net;
using System.Text;

namespace PolhemMd.UnitTests;

/// <summary>Answers web requests from a table of addresses, for tests that read documents from the web.</summary>
internal sealed class FakeHttpHandler : HttpMessageHandler
{
    private readonly Dictionary<string, Func<HttpResponseMessage>> _answers = new(StringComparer.Ordinal);

    private readonly List<Uri> _requests = [];

    /// <summary>The addresses asked for so far, in order.</summary>
    /// <remarks>Requests may come from several threads at once, as when images are read in parallel.</remarks>
    public IReadOnlyList<Uri> Requests
    {
        get
        {
            lock (_requests)
            {
                return [.. _requests];
            }
        }
    }

    /// <summary>When set, every answer waits for it, as a slow server would.</summary>
    public Task? Gate { get; set; }

    public FakeHttpHandler Text(string address, string text, string mediaType = "text/plain", string? charSet = "utf-8")
    {
        _answers[address] = () =>
        {
            var content = new ByteArrayContent(Encoding.UTF8.GetBytes(text));
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(mediaType) { CharSet = charSet };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        };
        return this;
    }

    public FakeHttpHandler Answer(string address, Func<HttpResponseMessage> answer)
    {
        _answers[address] = answer;
        return this;
    }

    public HttpClient Client() => new(this);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        lock (_requests)
        {
            _requests.Add(request.RequestUri!);
        }
        if (Gate is { } gate)
        {
            await gate;
        }
        return _answers.TryGetValue(request.RequestUri!.ToString(), out var answer)
            ? answer()
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }
}
