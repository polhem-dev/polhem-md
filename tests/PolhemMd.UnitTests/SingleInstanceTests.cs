namespace PolhemMd.UnitTests;

public sealed class SingleInstanceTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private static string UniqueName() => $"PolhemMdTest-{Guid.NewGuid():N}"[..28];

    // A mutex belongs to the thread that took it, so each scenario runs on threads of its own, blocking as the app's main
    // thread does, and the test awaits it.

    [Fact(DisplayName = "The first start claims the app and a later one hands its files to it")]
    public async Task HandsOffToTheFirst()
    {
        var (handedOff, received) = await Task.Run(() => HandOff(UniqueName(), ["/docs/a.md", "/docs/文件 b.md"]), TestContext.Current.CancellationToken);

        Assert.True(handedOff);
        Assert.Equal(["/docs/a.md", "/docs/文件 b.md"], received);
    }

    [Fact(DisplayName = "Once the app quits, the next start claims it")]
    public async Task ClaimsAfterTheFirstQuits()
    {
        var name = UniqueName();
        await Task.Run(() => SingleInstance.Start(name, [], out _)!.Dispose(), TestContext.Current.CancellationToken);

        var next = await Task.Run(() =>
        {
            using var claim = SingleInstance.Start(name, [], out var handedOff);
            return (claim is not null, handedOff);
        }, TestContext.Current.CancellationToken);

        Assert.Equal((true, false), next);
    }

    [Fact(DisplayName = "The app drops a start that sends something else, and takes the next one")]
    public async Task DropsABadStart()
    {
        var (handedOff, received) = await Task.Run(() => HandOff(UniqueName(), ["/docs/a.md"], sendBadStartFirst: true), TestContext.Current.CancellationToken);

        Assert.True(handedOff);
        Assert.Equal(["/docs/a.md"], received);
    }

    private static (bool HandedOff, IReadOnlyList<string>? Received) HandOff(string name, string[] paths, bool sendBadStartFirst = false)
    {
        using var first = SingleInstance.Start(name, [], out var firstHandedOff);
        Assert.NotNull(first);
        Assert.False(firstHandedOff);
        var received = new TaskCompletionSource<IReadOnlyList<string>>();
        first.Listen(p =>
        {
            received.TrySetResult(p);
            return Task.CompletedTask;
        });
        if (sendBadStartFirst)
        {
            SendBadStart(name);
        }
        // A thread of its own: waiting on a task may run it on this thread, which owns the mutex already and would take it
        // again.
        SingleInstance? later = null;
        var handedOff = false;
        var start = new Thread(() => later = SingleInstance.Start(name, paths, out handedOff));
        start.Start();
        start.Join();
        Assert.Null(later);
        return (handedOff, received.Task.Wait(Wait) ? received.Task.Result : null);
    }

    /// <summary>
    /// Sends a message of another version. The app drops it and closes the pipe, which each system reports at its own
    /// moment: as the end of the answer, or as a broken pipe on the write or the read. What matters is the next start.
    /// </summary>
    private static void SendBadStart(string name)
    {
        using var bad = new System.IO.Pipes.NamedPipeClientStream(".", name, System.IO.Pipes.PipeDirection.InOut, System.IO.Pipes.PipeOptions.CurrentUserOnly);
        bad.Connect(Wait);
        int answer;
        try
        {
            bad.Write([99, 0, 0, 0, 0]);
            bad.Flush();
            answer = bad.ReadByte();
        }
        catch (IOException)
        {
            answer = -1;
        }
        Assert.Equal(-1, answer);
    }

    [Fact(DisplayName = "A start that finds no app listening does not hand off, and runs as an app of its own")]
    public void NoListener() =>
        Assert.False(SingleInstance.TryHandOff(UniqueName(), ["/docs/a.md"], TimeSpan.FromMilliseconds(200)));

    [Fact(DisplayName = "Paths read back as they were sent, in order")]
    public async Task RoundTrip()
    {
        string[] paths = ["/a.md", @"C:\Users\Jeff\文件\b.markdown", ""];
        using var stream = new MemoryStream(SingleInstance.Encode(paths));

        Assert.Equal(paths, await SingleInstance.ReadAsync(stream, TestContext.Current.CancellationToken));
    }

    [Fact(DisplayName = "Paths past the most a message carries are left out")]
    public async Task LimitsPaths()
    {
        using var stream = new MemoryStream(SingleInstance.Encode([.. Enumerable.Range(0, 2000).Select(i => $"/{i}.md")]));

        var paths = await SingleInstance.ReadAsync(stream, TestContext.Current.CancellationToken);

        Assert.Equal(1024, paths.Count);
        Assert.Equal("/1023.md", paths[^1]);
    }

    [Fact(DisplayName = "A message of another version is refused")]
    public async Task RefusesAnotherVersion()
    {
        var bytes = SingleInstance.Encode(["/a.md"]);
        bytes[0] = 99;
        using var stream = new MemoryStream(bytes);

        await Assert.ThrowsAsync<InvalidDataException>(() => SingleInstance.ReadAsync(stream, TestContext.Current.CancellationToken));
    }

    [Fact(DisplayName = "A message that claims more paths than allowed is refused before they are read")]
    public async Task RefusesTooManyPaths()
    {
        using var stream = new MemoryStream([1, 0xFF, 0xFF, 0xFF, 0x7F]);

        await Assert.ThrowsAsync<InvalidDataException>(() => SingleInstance.ReadAsync(stream, TestContext.Current.CancellationToken));
    }

    [Fact(DisplayName = "A message cut short is refused")]
    public async Task RefusesATruncatedMessage()
    {
        var bytes = SingleInstance.Encode(["/docs/a.md"]);
        using var stream = new MemoryStream(bytes[..^3]);

        await Assert.ThrowsAsync<EndOfStreamException>(() => SingleInstance.ReadAsync(stream, TestContext.Current.CancellationToken));
    }
}
