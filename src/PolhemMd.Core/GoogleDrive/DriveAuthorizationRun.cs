namespace PolhemMd.GoogleDrive;

/// <summary>The one authorization in the browser that may run at a time.</summary>
internal sealed class DriveAuthorizationRun : IDisposable
{
    private readonly Lock _lock = new();
    private Task<DriveAuthorization>? _authorization;
    private DrivePick _pick;
    private CancellationTokenSource? _cancel;

    /// <summary>Whether an authorization is waiting for the user in the browser.</summary>
    public bool IsRunning
    {
        get
        {
            lock (_lock)
            {
                return _authorization is { IsCompleted: false };
            }
        }
    }

    /// <summary>
    /// Starts <paramref name="authorize"/> on the caller's thread, unless an authorization runs: a call that only wants a
    /// connection, or picks the same, gets the running one, and any other ends at once as cancelled.
    /// </summary>
    public Task<DriveAuthorization> Start(DrivePick pick, Func<CancellationToken, Task<DriveAuthorization>> authorize)
    {
        lock (_lock)
        {
            if (_authorization is { IsCompleted: false } running)
            {
                // The one running gives a connection to a caller that only wants one, but not what another kind of pick wants.
                return pick == DrivePick.None || pick == _pick ? running : Task.FromResult(DriveAuthorization.Cancelled);
            }
            _pick = pick;
            _cancel?.Dispose();
            _cancel = new CancellationTokenSource();
            _authorization = authorize(_cancel.Token);
            return _authorization;
        }
    }

    /// <summary>Stops the authorization that runs, if any.</summary>
    public void Cancel()
    {
        lock (_lock)
        {
            _cancel?.Cancel();
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _cancel?.Dispose();
            _cancel = null;
        }
    }
}
