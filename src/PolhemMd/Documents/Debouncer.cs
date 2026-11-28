namespace PolhemMd.Documents;

/// <summary>
/// Runs an action once a burst of triggers has been quiet for a delay: each trigger restarts the wait.
/// </summary>
/// <remarks>The action runs on a timer thread; a caller that touches the UI posts back to it.</remarks>
internal sealed class Debouncer : IDisposable
{
    private readonly TimeSpan _delay;
    private readonly Action _action;
    private readonly ITimer _timer;
    private readonly Lock _gate = new();
    private bool _pending;

    public Debouncer(TimeSpan delay, Action action, TimeProvider? timeProvider = null)
    {
        _delay = delay;
        _action = action;
        _timer = (timeProvider ?? TimeProvider.System).CreateTimer(_ => Fire(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public bool IsPending
    {
        get
        {
            lock (_gate)
            {
                return _pending;
            }
        }
    }

    /// <summary>Starts the wait, or starts it again when it is already running.</summary>
    public void Trigger()
    {
        lock (_gate)
        {
            _pending = true;
            _timer.Change(_delay, Timeout.InfiniteTimeSpan);
        }
    }

    public void Cancel()
    {
        lock (_gate)
        {
            _pending = false;
            _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
    }

    private void Fire()
    {
        lock (_gate)
        {
            if (!_pending)
            {
                return;
            }
            _pending = false;
        }
        _action();
    }

    public void Dispose() => _timer.Dispose();
}
