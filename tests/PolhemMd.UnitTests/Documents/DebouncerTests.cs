using PolhemMd.Documents;

namespace PolhemMd.UnitTests.Documents;

public sealed class DebouncerTests
{
    private static readonly TimeSpan s_delay = TimeSpan.FromSeconds(1);

    [Fact(DisplayName = "The action runs once the delay passes after the last trigger")]
    public void RunsAfterQuiet()
    {
        var clock = new ManualTimeProvider();
        var runs = 0;
        using var debouncer = new Debouncer(s_delay, () => runs++, clock);

        debouncer.Trigger();
        clock.Advance(TimeSpan.FromMilliseconds(600));
        debouncer.Trigger();
        clock.Advance(TimeSpan.FromMilliseconds(600));
        Assert.Equal(0, runs);
        Assert.True(debouncer.IsPending);

        clock.Advance(TimeSpan.FromMilliseconds(400));
        Assert.Equal(1, runs);
        Assert.False(debouncer.IsPending);
    }

    [Fact(DisplayName = "A cancelled wait does not run the action")]
    public void Cancel()
    {
        var clock = new ManualTimeProvider();
        var runs = 0;
        using var debouncer = new Debouncer(s_delay, () => runs++, clock);

        debouncer.Trigger();
        debouncer.Cancel();
        clock.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(0, runs);
    }
}
