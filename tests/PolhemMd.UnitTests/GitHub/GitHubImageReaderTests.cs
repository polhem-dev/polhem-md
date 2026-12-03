using System.Net;
using PolhemMd.Credentials;
using PolhemMd.GitHub;

namespace PolhemMd.UnitTests.GitHub;

public sealed class GitHubImageReaderTests
{
    private static readonly byte[] s_png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D, 0x49, 0x48, 0x44, 0x52];

    private static readonly GitHubFile s_document = new("octo", "private-notes", "main", "docs/README.md");

    private const string ApiImage = "https://api.github.com/repos/octo/private-notes/contents/docs/images/x.png?ref=main";

    [Fact(DisplayName = "An image in the document's private repository is read through the API with the user's token")]
    public async Task ReadsRepositoryImageWithToken()
    {
        var web = new FakeWeb().On(ApiImage, () => Image("application/vnd.github.raw"));

        var image = await Reader(web).ReadAsync(Relative("images/x.png"), s_document, _ => true, CancellationToken.None);

        Assert.NotNull(image);
        Assert.Equal("image/png", image.MediaType);
        var request = Assert.Single(web.Requests);
        Assert.Equal(ApiImage, request.Address);
        Assert.Equal("Bearer token-1", request.Authorization);
        Assert.Equal("application/vnd.github.raw+json", request.Accept);
    }

    [Theory(DisplayName = "An image anywhere but the document's repository is read without the token")]
    [InlineData("https://example.com/images/x.png")]
    [InlineData("https://raw.githubusercontent.com/octo/other-repo/main/images/x.png")]
    [InlineData("https://raw.githubusercontent.com/someone/private-notes/main/images/x.png")]
    [InlineData("https://raw.githubusercontent.com.example.com/octo/private-notes/main/images/x.png")]
    [InlineData("https://raw.githubusercontent.com:8443/octo/private-notes/main/images/x.png")]
    [InlineData("https://github.com/octo/private-notes/blob/main/images/x.png")]
    [InlineData("http://raw.githubusercontent.com/octo/private-notes/main/images/x.png")]
    [InlineData("https://someone@raw.githubusercontent.com/octo/private-notes/main/images/x.png")]
    public async Task ReadsOtherImagesWithoutToken(string address)
    {
        var web = new FakeWeb().On(address, () => Image("image/png"));

        var image = await Reader(web).ReadAsync(new Uri(address), s_document, _ => true, CancellationToken.None);

        Assert.NotNull(image);
        var request = Assert.Single(web.Requests);
        Assert.Equal(new Uri(address).AbsoluteUri, request.Address);
        Assert.Null(request.Authorization);
    }

    [Fact(DisplayName = "A link that climbs out of the repository is read without the token")]
    public async Task ClimbingOutOfRepositoryIsAnotherRepository()
    {
        var source = Relative("../../../../other-owner/other-repo/main/x.png");
        var web = new FakeWeb().On(source.AbsoluteUri, () => Image("image/png"));

        await Reader(web).ReadAsync(source, s_document, _ => true, CancellationToken.None);

        var request = Assert.Single(web.Requests);
        Assert.StartsWith("https://raw.githubusercontent.com/other-owner/other-repo/", request.Address, StringComparison.Ordinal);
        Assert.Null(request.Authorization);
    }

    [Theory(DisplayName = "An escaped slash or dot never walks the API path out of the repository's contents")]
    [InlineData("https://raw.githubusercontent.com/octo/private-notes/main/a%2F..%2F..%2F..%2Fother%2Fcontents%2Fx.png")]
    [InlineData("https://raw.githubusercontent.com/octo/private-notes/main/a%5C..%5Cx.png")]
    public void EscapedTraversalIsNotRepositoryImage(string address) =>
        Assert.Null(GitHubImageReader.ApiAddress(new Uri(address), s_document));

    [Fact(DisplayName = "The host's case does not keep an image in the repository from being read with the token")]
    public void HostCaseDoesNotMatter() =>
        Assert.Equal(ApiImage, GitHubImageReader.ApiAddress(new Uri("https://RAW.GitHubUserContent.com/Octo/Private-Notes/main/docs/images/x.png"), s_document)?.AbsoluteUri);

    [Fact(DisplayName = "When the API does not give the image, its raw address is read without the token")]
    public async Task ApiFailureFallsBackToRawWithoutToken()
    {
        var source = Relative("images/x.png");
        var web = new FakeWeb()
            .On(ApiImage, () => new HttpResponseMessage(HttpStatusCode.Forbidden))
            .On(source.AbsoluteUri, () => Image("image/png"));

        Assert.NotNull(await Reader(web).ReadAsync(source, s_document, _ => true, CancellationToken.None));

        Assert.Equal([ApiImage, source.AbsoluteUri], web.Requests.Select(r => r.Address));
        Assert.Equal("Bearer token-1", web.Requests[0].Authorization);
        Assert.Null(web.Requests[1].Authorization);
    }

    [Fact(DisplayName = "An SVG that a redirect brought from another host is not drawn")]
    public async Task RedirectedSvgIsRefused()
    {
        const string badge = "https://badges.example.com/status.svg";
        var web = new FakeWeb()
            .On(badge, () => Redirect(HttpStatusCode.Found, "https://elsewhere.example.org/status.svg"))
            .On("https://elsewhere.example.org/status.svg", () =>
            {
                var content = new StringContent("<svg xmlns=\"http://www.w3.org/2000/svg\"/>");
                content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/svg+xml");
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
            });

        Assert.Null(await Reader(web).ReadAsync(new Uri(badge), s_document, _ => true, CancellationToken.None));
        Assert.Equal(2, web.Requests.Count);
    }

    [Fact(DisplayName = "A redirect from the API to another host is followed without the token")]
    public async Task RedirectToOtherHostDropsToken()
    {
        const string elsewhere = "https://objects.example.net/blob/x.png";
        var web = new FakeWeb()
            .On(ApiImage, () => Redirect(HttpStatusCode.Found, elsewhere))
            .On(elsewhere, () => Image("image/png"));

        var image = await Reader(web).ReadAsync(Relative("images/x.png"), s_document, _ => true, CancellationToken.None);

        Assert.NotNull(image);
        Assert.Equal([ApiImage, elsewhere], web.Requests.Select(r => r.Address));
        Assert.Equal("Bearer token-1", web.Requests[0].Authorization);
        Assert.Null(web.Requests[1].Authorization);
    }

    [Fact(DisplayName = "A redirect from the API to the API itself is followed without the token too")]
    public async Task RedirectWithinApiDropsToken()
    {
        const string moved = "https://api.github.com/repositories/42/contents/docs/images/x.png?ref=main";
        var web = new FakeWeb()
            .On(ApiImage, () => Redirect(HttpStatusCode.MovedPermanently, moved))
            .On(moved, () => new HttpResponseMessage(HttpStatusCode.NotFound));

        Assert.Null(await Reader(web).ReadAsync(Relative("images/x.png"), s_document, _ => true, CancellationToken.None));

        Assert.Equal(moved, web.Requests[1].Address);
        Assert.All(web.Requests.Skip(1), r => Assert.Null(r.Authorization));
    }

    [Fact(DisplayName = "A redirect the preview's rules refuse, or one from https to http, is not followed")]
    public async Task RefusedRedirectsAreNotFollowed()
    {
        var web = new FakeWeb()
            .On("https://example.com/a.png", () => Redirect(HttpStatusCode.Found, "https://tracker.example.org/a.png"))
            .On("https://example.com/b.png", () => Redirect(HttpStatusCode.Found, "http://example.com/b.png"));
        var reader = Reader(web);

        Assert.Null(await reader.ReadAsync(new Uri("https://example.com/a.png"), s_document, target => target.Host != "tracker.example.org", CancellationToken.None));
        Assert.Null(await reader.ReadAsync(new Uri("https://example.com/b.png"), s_document, _ => true, CancellationToken.None));

        Assert.Equal(["https://example.com/a.png", "https://example.com/b.png"], web.Requests.Select(r => r.Address));
    }

    [Fact(DisplayName = "Signed out, an image in the repository is read from its raw address without a token")]
    public async Task SignedOutReadsRawAddress()
    {
        var source = Relative("images/x.png");
        var web = new FakeWeb().On(source.AbsoluteUri, () => Image("image/png"));

        Assert.NotNull(await Reader(web, signedIn: false).ReadAsync(source, s_document, _ => true, CancellationToken.None));

        var request = Assert.Single(web.Requests);
        Assert.Equal(source.AbsoluteUri, request.Address);
        Assert.Null(request.Authorization);
    }

    private static Uri Relative(string path) => new(s_document.RawAddress, path);

    private static GitHubImageReader Reader(FakeWeb web, bool signedIn = true)
    {
        var store = new InMemoryCredentialStore();
        if (signedIn)
        {
            store.Set(GitHubApp.CredentialAccount, new GitHubToken("token-1", null, null, null).Serialize());
        }
        var http = new HttpClient(web);
        var session = new GitHubSession(Task.FromResult<ICredentialStore>(store), new GitHubSignIn(http, TimeProvider.System), TimeProvider.System);
        return new GitHubImageReader(http, session);
    }

    private static HttpResponseMessage Image(string mediaType)
    {
        var content = new ByteArrayContent(s_png);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(mediaType);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    private static HttpResponseMessage Redirect(HttpStatusCode status, string location)
    {
        var response = new HttpResponseMessage(status);
        response.Headers.Location = new Uri(location);
        return response;
    }

    /// <summary>Answers full addresses from a table, and keeps every request with the credentials it carried.</summary>
    private sealed class FakeWeb : HttpMessageHandler
    {
        private readonly Dictionary<string, Func<HttpResponseMessage>> _answers = new(StringComparer.Ordinal);

        public List<(string Address, string? Authorization, string? Accept)> Requests { get; } = [];

        public FakeWeb On(string address, Func<HttpResponseMessage> answer)
        {
            _answers[new Uri(address).AbsoluteUri] = answer;
            return this;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var address = request.RequestUri!.AbsoluteUri;
            Requests.Add((address, request.Headers.Authorization?.ToString(), request.Headers.Accept.ToString()));
            return Task.FromResult(_answers.TryGetValue(address, out var answer) ? answer() : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }
}
