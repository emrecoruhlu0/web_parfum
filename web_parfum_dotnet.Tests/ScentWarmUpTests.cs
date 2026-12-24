using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WebParfum.Services;

namespace WebParfum.Tests;

public class ScentWarmUpTests
{
    private sealed class BrokenScopes : IServiceScopeFactory
    {
        public int Calls;

        public IServiceScope CreateScope()
        {
            Calls++;
            throw new InvalidOperationException("db");
        }
    }

    private sealed class ListLogger : ILogger<ScentSimilarityService>
    {
        public readonly List<(LogLevel Level, Exception? Error)> Entries = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error,
            Func<TState, Exception?, string> formatter) => Entries.Add((level, error));
    }

    [Fact]
    public async Task Failed_warm_up_is_logged_and_the_next_request_builds_again()
    {
        var scopes = new BrokenScopes();
        var logger = new ListLogger();
        var service = new ScentSimilarityService(scopes, logger);

        await service.WarmUpAsync();

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.IsType<InvalidOperationException>(entry.Error);
        await Assert.ThrowsAsync<InvalidOperationException>(service.GetIndexAsync);
        Assert.Equal(2, scopes.Calls);
    }
}
