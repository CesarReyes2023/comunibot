using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Tests;

public class PostgresReadinessTests
{
    [Fact]
    public async Task UnavailableDatabaseIsNotReady()
    {
        await using var source = NpgsqlDataSource.Create(
            "Host=127.0.0.1;Port=1;Database=unavailable;Username=unavailable;Timeout=1;Pooling=false");
        var readiness = new PostgresReadiness(source);
        Assert.False(await readiness.IsReadyAsync(default));
    }

    [Fact]
    public async Task CallerCancellationIsPropagated()
    {
        await using var source = NpgsqlDataSource.Create(
            "Host=127.0.0.1;Port=1;Database=unavailable;Username=unavailable;Pooling=false");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new PostgresReadiness(source).IsReadyAsync(cancellation.Token));
    }
}
