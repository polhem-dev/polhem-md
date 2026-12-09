using System.Buffers.Binary;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace PolhemMd;

/// <summary>
/// Keeps one running app per user on Windows and Linux: a later start hands the files on its command line to the
/// running app and exits, so a file opened from the file manager opens in a tab of the running app.
/// </summary>
/// <remarks>
/// A named mutex decides which process runs the app, and a named pipe carries the files. The pipe alone cannot decide
/// it: on Unix a second pipe server takes over the socket of the first without an error. macOS needs neither, because
/// the system hands a file to the running app itself (<see cref="AppSession.OnActivatedAsync"/>).
/// </remarks>
internal sealed partial class SingleInstance : IDisposable
{
    private const byte ProtocolVersion = 1;
    private const byte Received = 1;
    private const int MaxPaths = 1024;
    private const int MaxPathBytes = 64 * 1024;

    /// <summary>How long a later start waits for the running app before it runs as an app of its own.</summary>
    private static readonly TimeSpan HandOffTimeout = TimeSpan.FromSeconds(5);

    /// <summary>How long the running app waits for a connected start to send its files.</summary>
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(5);

    private readonly string _name;
    private readonly Mutex _mutex;
    private readonly CancellationTokenSource _stopping = new();
    private Task? _listening;

    private SingleInstance(string name, Mutex mutex)
    {
        _name = name;
        _mutex = mutex;
    }

    /// <summary>
    /// The name shared by the user's starts of the app. On Windows it also names the sign-in session, so a user signed
    /// in twice, for example over Remote Desktop, has an app in each. On Linux it does not, because a terminal is a
    /// session of its own, apart from the desktop's file manager.
    /// </summary>
    public static string NameForCurrentUser()
    {
        var owner = Environment.UserName;
        if (OperatingSystem.IsWindows())
        {
            using var process = System.Diagnostics.Process.GetCurrentProcess();
            owner = $"{Environment.UserDomainName}\\{owner}\\{process.SessionId}";
        }
        // NOTE: A Unix pipe is a socket file in the temporary folder, whose path may not exceed about a hundred bytes,
        // and the user name may hold characters a pipe name cannot; a short hash of it avoids both.
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(owner)), 0, 8);
        return $"PolhemMd-{hash}";
    }

    /// <summary>
    /// Claims the app for this process, or hands <paramref name="paths"/> to the process that has it.
    /// </summary>
    /// <returns>
    /// The claim, which <see cref="Listen"/> then serves; or <see langword="null"/> when another process has the app,
    /// with <paramref name="handedOff"/> telling whether it took the files, or when the system offers no named mutex.
    /// When the files were not handed off, this process runs as an app of its own.
    /// </returns>
    public static SingleInstance? Start(string name, IReadOnlyList<string> paths, out bool handedOff)
    {
        handedOff = false;
        Mutex mutex;
        try
        {
            mutex = new Mutex(false, name, new NamedWaitHandleOptions { CurrentUserOnly = true, CurrentSessionOnly = OperatingSystem.IsWindows() }, out _);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WaitHandleCannotBeOpenedException)
        {
            return null;
        }
        bool owned;
        try
        {
            owned = mutex.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            // The app that had the claim ended without releasing it, and this process has it now.
            owned = true;
        }
        if (owned)
        {
            return new SingleInstance(name, mutex);
        }
        mutex.Dispose();
        handedOff = TryHandOff(name, paths, HandOffTimeout);
        return null;
    }

    /// <summary>
    /// Serves later starts of the app: each one's files are given to <paramref name="started"/>, on a thread of the
    /// pool, and the start is told they arrived once it returns.
    /// </summary>
    public void Listen(Func<IReadOnlyList<string>, Task> started) =>
        _listening ??= Task.Run(() => ListenAsync(started, _stopping.Token), _stopping.Token);

    /// <summary>Sends <paramref name="paths"/> to the app that has the claim, and returns whether it took them.</summary>
    internal static bool TryHandOff(string name, IReadOnlyList<string> paths, TimeSpan timeout)
    {
        if (OperatingSystem.IsWindows())
        {
            // Windows lets only the process the user started bring a window to the front. This start passes that
            // right on, so the running app can show the file it opens.
            AllowSetForegroundWindow(AnyProcess);
        }
        try
        {
            // NOTE: The start's main thread has no synchronization context yet, so waiting here cannot deadlock.
            return HandOffAsync(name, paths, timeout).GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            return false;
        }
    }

    private static async Task<bool> HandOffAsync(string name, IReadOnlyList<string> paths, TimeSpan timeout)
    {
        using var timing = new CancellationTokenSource(timeout);
        await using var client = new NamedPipeClientStream(
            ".", name, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await client.ConnectAsync(timeout, timing.Token);
        await client.WriteAsync(Encode(paths), timing.Token);
        await client.FlushAsync(timing.Token);
        var answer = new byte[1];
        return await client.ReadAsync(answer, timing.Token) == 1 && answer[0] == Received;
    }

    private async Task ListenAsync(Func<IReadOnlyList<string>, Task> started, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(
                    _name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync(cancellationToken);
                using var reading = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                reading.CancelAfter(ReadTimeout);
                var paths = await ReadAsync(server, reading.Token);
                await started(paths);
                server.WriteByte(Received);
                await server.FlushAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or OperationCanceledException)
            {
                // A start that broke off, sent something else or took too long is dropped, and the app waits for the
                // next one. The pause keeps a pipe that keeps failing from taking a processor.
                await Task.Delay(TimeSpan.FromMilliseconds(200), CancellationToken.None);
            }
        }
    }

    internal static byte[] Encode(IReadOnlyList<string> paths)
    {
        if (paths.Count > MaxPaths)
        {
            paths = [.. paths.Take(MaxPaths)];
        }
        using var stream = new MemoryStream();
        stream.WriteByte(ProtocolVersion);
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(number, paths.Count);
        stream.Write(number);
        foreach (var path in paths)
        {
            var bytes = Encoding.UTF8.GetBytes(path);
            BinaryPrimitives.WriteInt32LittleEndian(number, bytes.Length);
            stream.Write(number);
            stream.Write(bytes);
        }
        return stream.ToArray();
    }

    internal static async Task<IReadOnlyList<string>> ReadAsync(Stream stream, CancellationToken cancellationToken)
    {
        var number = new byte[4];
        var version = new byte[1];
        await stream.ReadExactlyAsync(version, cancellationToken);
        if (version[0] != ProtocolVersion)
        {
            throw new InvalidDataException("The start of the app speaks another version.");
        }
        await stream.ReadExactlyAsync(number, cancellationToken);
        var count = BinaryPrimitives.ReadInt32LittleEndian(number);
        if (count is < 0 or > MaxPaths)
        {
            throw new InvalidDataException("The start of the app sent too many paths.");
        }
        var paths = new List<string>(count);
        for (var i = 0; i < count; i++)
        {
            await stream.ReadExactlyAsync(number, cancellationToken);
            var length = BinaryPrimitives.ReadInt32LittleEndian(number);
            if (length is < 0 or > MaxPathBytes)
            {
                throw new InvalidDataException("The start of the app sent a path too long.");
            }
            var bytes = new byte[length];
            await stream.ReadExactlyAsync(bytes, cancellationToken);
            paths.Add(Encoding.UTF8.GetString(bytes));
        }
        return paths;
    }

    public void Dispose()
    {
        _stopping.Cancel();
        if (_listening is not null)
        {
            // How the listener ended, or whether it ended in time, does not matter once the app quits.
            _listening.WaitAsync(TimeSpan.FromSeconds(1), CancellationToken.None).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing).GetAwaiter().GetResult();
        }
        _stopping.Dispose();
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }

    private const int AnyProcess = -1;

    [SupportedOSPlatform("windows")]
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(int processId);
}
