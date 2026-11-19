using Comunibot.Application.Cases;
using Comunibot.Application.Conversations;
using Comunibot.Domain.Cases;
using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Tests;

public sealed class CommunityCaseTests
{
    [Theory]
    [InlineData("open", "closed", false)]
    [InlineData("open", "in_progress", true)]
    [InlineData("in_progress", "resolved", true)]
    [InlineData("resolved", "closed", true)]
    [InlineData("closed", "in_progress", true)]
    [InlineData("sent", "sent", false)]
    public void LifecycleDoesNotInventSubmission(string current, string next, bool allowed)
        => Assert.Equal(allowed, CaseLifecycle.CanTransition(current, next));

    [PostgresFact]
    public async Task CasesKeepSnapshotsHistoryPermissionsAndAtomicUpdates()
    {
        var connection = Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!;
        await using var database = NpgsqlDataSource.Create(connection);
        var schema = "cases_" + Guid.NewGuid().ToString("N");
        await Execute(database, $"CREATE SCHEMA {schema}");
        try
        {
            await using var source = NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(connection) { SearchPath = schema }.ConnectionString);
            await new DatabaseMigrator(source).MigrateAsync();
            await new DatabaseMigrator(source).MigrateAsync();
            var actor = new TestOperator(IsAdministrator: true);
            var cases = new PostgresCommunityCases(source, actor);
            var chat = new ConversationService(new PostgresConversationStore(source, actor));
            var id = (await chat.SendAsync("basura", null, default))!.ConversationId;
            Assert.Equal(CaseResultKind.Conflict, (await cases.CreateAsync(id, default)).Kind);
            foreach (var message in new[] { "Queens", "Astoria", "31st Ave y 35th St", "2026-01-15", "confirmar" }) await chat.SendAsync(message, id, default);
            var created = await Task.WhenAll(cases.CreateAsync(id, default), cases.CreateAsync(id, default));
            Assert.Equal(created[0].Entry!.Id, created[1].Entry!.Id);
            Assert.Single((await cases.HistoryAsync(id, 0, 100, default))!);
            await chat.SendAsync("reiniciar", id, default);
            Assert.Equal("Astoria", (await cases.GetAsync(id, default))!.Snapshot.Neighborhood);
            Assert.Equal(created[0].Entry!.Id, (await cases.CreateAsync(id, default)).Entry!.Id);
            var denied = new PostgresCommunityCases(source, new TestOperator("stranger"));
            Assert.Null(await denied.GetAsync(id, default));
            Assert.Null(await denied.HistoryAsync(id, 0, 50, default));
            Assert.Empty(await denied.ListAsync(null, 50, false, default));
            Assert.Equal(CaseResultKind.NotFound, (await denied.UpdateAsync(id, new("in_progress", null, null, 1), default)).Kind);
            Assert.Equal(CaseResultKind.Conflict, (await cases.UpdateAsync(id, new("open", null, DateTimeOffset.UtcNow.AddMinutes(-1), 1), default)).Kind);
            Assert.Empty(await cases.ListAsync(null, 50, true, default));
            var updated = await cases.UpdateAsync(id, new("in_progress", null, DateTimeOffset.UtcNow.AddDays(1), 1), default);
            Assert.Equal(2, updated.Entry!.Version);
            Assert.Equal(CaseResultKind.Conflict, (await cases.UpdateAsync(id, new("in_progress", null, null, 1), default)).Kind);
            await Execute(source, "UPDATE community_cases SET follow_up_at = now() - interval '1 minute'");
            Assert.Single(await cases.ListAsync(null, 50, true, default));
            Assert.Empty(await cases.ListAsync(id, 50, false, default));
            var bad = new PostgresCommunityCases(source, new TestOperator(new string('x', 257), IsAdministrator: true));
            await Assert.ThrowsAsync<PostgresException>(() => bad.UpdateAsync(id, new("resolved", "unable_to_confirm", null, 2), default));
            Assert.Equal(2, (await cases.GetAsync(id, default))!.Version);
            Assert.Equal(2, (await cases.HistoryAsync(id, 0, 100, default))!.Count);
            await cases.UpdateAsync(id, new("resolved", "collection_completed", null, 2), default);
            await cases.UpdateAsync(id, new("closed", "collection_completed", null, 3), default);
            Assert.Equal("closed", (await cases.GetAsync(id, default))!.State);
            Assert.Empty(await cases.ListAsync(null, 50, true, default));
            var events = (await cases.HistoryAsync(id, 0, 2, default))!;
            Assert.Equal(2, events.Count);
            Assert.Equal(2, (await cases.HistoryAsync(id, events[^1].Id, 100, default))!.Count);
            Assert.Equal("in_progress", (await cases.UpdateAsync(id, new("in_progress", null, null, 4), default)).Entry!.State);
        }
        finally { await Execute(database, $"DROP SCHEMA {schema} CASCADE"); }
    }
    private static async Task Execute(NpgsqlDataSource source, string sql)
    {
        await using var command = source.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }
}
