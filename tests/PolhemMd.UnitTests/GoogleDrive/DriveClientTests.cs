using System.Net;
using System.Text;
using PolhemMd.Credentials;
using PolhemMd.Documents;
using PolhemMd.GoogleDrive;

namespace PolhemMd.UnitTests.GoogleDrive;

public sealed class DriveClientTests : IDisposable
{
    private readonly FakeDrive _drive = new();
    private readonly FakeDriveSignIn _signIn = new();
    private readonly InMemoryCredentialStore _store = FakeDrive.ConnectedStore();
    private readonly DriveSession _session;
    private readonly DriveClient _client;

    public DriveClientTests()
    {
        _session = new DriveSession(Task.FromResult<ICredentialStore>(_store), _signIn, TimeProvider.System);
        _client = new DriveClient(new HttpClient(_drive, disposeHandler: false), _session);
    }

    public void Dispose()
    {
        _session.Dispose();
        _drive.Dispose();
    }

    [Fact(DisplayName = "Reading a file gives its text, byte order mark and line ends as they are, with its name and revision")]
    public async Task Reads()
    {
        _drive.Metadata("f1", "notes.md", "rev1").Content("f1", [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("# Notes\r\n")]);

        var content = await _client.ReadAsync("f1", TestContext.Current.CancellationToken);

        Assert.Equal(new DriveFile("f1", "notes.md", "rev1"), content.File);
        Assert.Equal(new DocumentText("# Notes\r\n", true), content.Text);
        Assert.Equal(["GET files/f1", "GET files/f1 media", "GET files/f1"], _drive.Keys);
        Assert.All(_drive.Requests, r => Assert.Equal("Bearer access-1", r.Authorization));
    }

    [Fact(DisplayName = "A file that changed while it was read is read again, so the text and its revision belong together")]
    public async Task ReadsAgain()
    {
        _drive.Metadata("f1", "notes.md", "rev1").Metadata("f1", "notes.md", "rev2").Metadata("f1", "notes.md", "rev2")
            .Content("f1", "old").Content("f1", "new");

        var content = await _client.ReadAsync("f1", TestContext.Current.CancellationToken);

        Assert.Equal("rev2", content.File.Revision);
        Assert.Equal("new", content.Text.Text);
    }

    [Fact(DisplayName = "A file that keeps changing while it is read is given with the revision before, so an upload of changes to it finds the conflict")]
    public async Task KeepsChanging()
    {
        _drive.Metadata("f1", "notes.md", "rev1").Metadata("f1", "notes.md", "rev2").Metadata("f1", "notes.md", "rev3")
            .Content("f1", "old").Content("f1", "new");

        var content = await _client.ReadAsync("f1", TestContext.Current.CancellationToken);

        Assert.Equal("rev2", content.File.Revision);
        Assert.Equal("new", content.Text.Text);
        Assert.True((await _client.SaveAsync(content, new DocumentText("mine", false), TestContext.Current.CancellationToken)).IsConflict);
    }

    [Fact(DisplayName = "A file larger than the app opens is not downloaded")]
    public async Task TooLarge()
    {
        _drive.On("GET files/f1", """{"id":"f1","name":"big.md","headRevisionId":"rev1","size":"104857600"}""").Content("f1", "x");

        await Assert.ThrowsAsync<DriveException>(() => _client.ReadAsync("f1", TestContext.Current.CancellationToken));

        Assert.DoesNotContain("GET files/f1 media", _drive.Keys);
    }

    [Fact(DisplayName = "A download that turns out larger than the app opens stops")]
    public async Task TooLargeBody()
    {
        _drive.Metadata("f1", "big.md", "rev1").Content("f1", new byte[(5 * 1024 * 1024) + 1]);

        var ex = await Assert.ThrowsAsync<DriveException>(() => _client.ReadAsync("f1", TestContext.Current.CancellationToken));

        Assert.Equal(DriveFailure.Other, ex.Failure);
    }

    [Fact(DisplayName = "Saving uploads the text in the file's own encoding when the file is still at the revision it was read at")]
    public async Task Saves()
    {
        _drive.Metadata("f1", "notes.md", "rev1").Uploaded("f1", "notes.md", "rev2");
        var original = new DriveFileContent(new DriveFile("f1", "notes.md", "rev1"), new DocumentText("old\r\n", true));
        var text = new DocumentText("new\r\n", true);

        var result = await _client.SaveAsync(original, text, TestContext.Current.CancellationToken);

        Assert.False(result.IsConflict);
        Assert.Equal(new DriveFileContent(new DriveFile("f1", "notes.md", "rev2"), text), result.Saved);
        Assert.Equal([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("new\r\n")], Assert.Single(_drive.Uploads("f1")));
    }

    [Fact(DisplayName = "A file that changed on Drive since it was read is not uploaded to, and the conflict is reported")]
    public async Task Conflict()
    {
        _drive.Metadata("f1", "notes.md", "rev9").Uploaded("f1", "notes.md", "rev10");
        var original = new DriveFileContent(new DriveFile("f1", "notes.md", "rev1"), new DocumentText("old", false));

        var result = await _client.SaveAsync(original, new DocumentText("new", false), TestContext.Current.CancellationToken);

        Assert.True(result.IsConflict);
        Assert.Empty(_drive.Uploads("f1"));
    }

    [Fact(DisplayName = "A token Drive refuses is refreshed and the request sent once more")]
    public async Task RetriesRefused()
    {
        _drive.On("GET files/f1", HttpStatusCode.Unauthorized, """{"error":{"code":401,"message":"Invalid Credentials"}}""")
            .Metadata("f1", "notes.md", "rev1");

        var file = await _client.FileAsync("f1", TestContext.Current.CancellationToken);

        Assert.Equal("rev1", file.Revision);
        Assert.Equal(["refresh-1"], _signIn.Refreshed);
        Assert.Equal(["Bearer access-1", "Bearer access-2"], _drive.Requests.Select(r => r.Authorization));
    }

    [Fact(DisplayName = "A token Drive refuses again asks the user to reconnect, and opens no browser")]
    public async Task RefusedAgain()
    {
        _drive.On("GET files/f1", HttpStatusCode.Unauthorized, """{"error":{"code":401,"message":"Invalid Credentials"}}""");

        var ex = await Assert.ThrowsAsync<DriveException>(() => _client.FileAsync("f1", TestContext.Current.CancellationToken));

        Assert.Equal(DriveFailure.ReconnectNeeded, ex.Failure);
        Assert.Equal(2, _drive.Requests.Count);
        Assert.Equal(0, _signIn.BrowserOpened);
    }

    [Fact(DisplayName = "A file Drive does not find, one in the trash and a Google Docs file are not found")]
    public async Task NotFound()
    {
        _drive.Metadata("trashed", "a.md", "rev1", trashed: true)
            .On("GET files/doc", """{"id":"doc","name":"Doc","mimeType":"application/vnd.google-apps.document"}""");

        foreach (var id in new[] { "missing", "trashed", "doc" })
        {
            var ex = await Assert.ThrowsAsync<DriveException>(() => _client.FileAsync(id, TestContext.Current.CancellationToken));
            Assert.Equal(DriveFailure.NotFound, ex.Failure);
        }
    }

    [Fact(DisplayName = "Another error says what Drive said")]
    public async Task OtherError()
    {
        _drive.On("GET files/f1", HttpStatusCode.Forbidden, """{"error":{"code":403,"message":"Rate limit exceeded."}}""");

        var ex = await Assert.ThrowsAsync<DriveException>(() => _client.FileAsync("f1", TestContext.Current.CancellationToken));

        Assert.Equal(DriveFailure.Other, ex.Failure);
        Assert.Equal("Rate limit exceeded.", ex.Message);
    }

    [Fact(DisplayName = "The account is the email address Drive gives")]
    public async Task Account()
    {
        _drive.Account("octo@example.com");

        Assert.Equal("octo@example.com", await _client.AccountAsync(TestContext.Current.CancellationToken));
    }

    [Theory(DisplayName = "A value in a Drive query escapes its quotes and backslashes")]
    [InlineData("images", "images")]
    [InlineData("it's", "it\\'s")]
    [InlineData("a\\b", "a\\\\b")]
    public void Quotes(string value, string quoted) => Assert.Equal(quoted, DriveClient.Quote(value));
}
