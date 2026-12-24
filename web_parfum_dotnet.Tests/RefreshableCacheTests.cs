using WebParfum.Services;

namespace WebParfum.Tests;

public class RefreshableCacheTests
{
    private sealed class ManualTime : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static readonly TimeSpan SixHours = TimeSpan.FromHours(6);

    [Fact]
    public async Task Concurrent_calls_load_once()
    {
        var gate = new TaskCompletionSource<int>();
        var loads = 0;
        var cache = new RefreshableCache<int>(() => { Interlocked.Increment(ref loads); return gate.Task; },
            SixHours, new ManualTime());

        var calls = Enumerable.Range(0, 20).Select(_ => cache.GetAsync()).ToList();
        gate.SetResult(7);

        Assert.All(await Task.WhenAll(calls), v => Assert.Equal(7, v));
        Assert.Equal(1, loads);
    }

    [Fact]
    public async Task Expires_after_lifetime()
    {
        var time = new ManualTime();
        var loads = 0;
        var cache = new RefreshableCache<int>(() => Task.FromResult(++loads), SixHours, time);

        Assert.Equal(1, await cache.GetAsync());
        time.Now += SixHours - TimeSpan.FromSeconds(1);
        Assert.Equal(1, await cache.GetAsync());
        time.Now += TimeSpan.FromSeconds(1);
        Assert.Equal(2, await cache.GetAsync());
    }

    [Fact]
    public async Task Invalidate_during_load_is_not_lost()
    {
        var first = new TaskCompletionSource<int>();
        var loads = 0;
        var cache = new RefreshableCache<int>(() => ++loads == 1 ? first.Task : Task.FromResult(loads),
            SixHours, new ManualTime());

        var pending = cache.GetAsync();
        cache.Invalidate();
        first.SetResult(1);

        Assert.Equal(1, await pending);
        Assert.Equal(2, await cache.GetAsync());
        Assert.Equal(2, await cache.GetAsync());
    }

    [Fact]
    public async Task Failed_load_is_retried()
    {
        var loads = 0;
        var cache = new RefreshableCache<int>(
            () => ++loads == 1
                ? Task.FromException<int>(new InvalidOperationException("db"))
                : Task.FromResult(loads),
            SixHours, new ManualTime());

        await Assert.ThrowsAsync<InvalidOperationException>(cache.GetAsync);
        Assert.Equal(2, await cache.GetAsync());
    }
}
