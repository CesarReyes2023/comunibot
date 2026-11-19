using Comunibot.Application.Conversations;
using Comunibot.Domain.Conversations;
using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Tests;

public sealed class HumanHandoffTests
{
    [Theory]
    [InlineData("pending", "in_progress", true)]
    [InlineData("pending", "closed", false)]
    [InlineData("in_progress", "closed", true)]
    [InlineData("closed", "pending", true)]
    [InlineData("closed", "in_progress", false)]
    [InlineData("pending", "pending", true)]
    [InlineData("unknown", "unknown", false)]
    public void TransitionsRequireAnExplicitAttentionStep(string current, string next, bool expected)
        => Assert.Equal(expected, HumanHandoff.CanTransition(current, next));

    [PostgresFact]
    public async Task RetriesDoNotDuplicateOrReopenAndConcurrentTransitionsHaveOneWinner()
    {
        await WithDatabase(async (source, connection) =>
        {
            var admin = new TestOperator(IsAdministrator: true);
            var id = await Conversation(source, admin);
            var store = new PostgresHumanHandoffs(source, admin);
            var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => store.RequestAsync(id, "missing_evidence", default)));
            Assert.All(results, result => Assert.Equal(1, result.Entry!.Version));
            Assert.Equal(1L, await Scalar(source, "SELECT count(*) FROM human_handoffs"));
            Assert.Equal(1L, await Scalar(source, "SELECT count(*) FROM human_handoff_events WHERE action = 'requested'"));
            Assert.Equal(HandoffResultKind.Conflict, (await store.TransitionAsync(id, "closed", 1, default)).Kind);
            var changes = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => store.TransitionAsync(id, "in_progress", 1, default)));
            Assert.Single(changes.Where(x => x.Kind == HandoffResultKind.Success));
            Assert.Single(changes.Where(x => x.Kind == HandoffResultKind.Conflict));
            Assert.Equal(3, (await store.TransitionAsync(id, "closed", 2, default)).Entry!.Version);
            Assert.Empty(await store.ListOpenAsync(null, 50, default));
            var retry = (await store.RequestAsync(id, "citizen_request", default)).Entry!;
            Assert.Equal("closed", retry.State);
            Assert.Equal("missing_evidence", retry.Reason);
            Assert.Equal(3, retry.Version);
            Assert.Equal(4, (await store.TransitionAsync(id, "pending", 3, default)).Entry!.Version);
            Assert.Equal(HandoffResultKind.Conflict, (await store.TransitionAsync(id, "closed", 2, default)).Kind);
            await using var reopened = NpgsqlDataSource.Create(connection);
            Assert.Equal("pending", (await new PostgresHumanHandoffs(reopened, admin).GetAsync(id, default))!.State);
            Assert.Equal(2L, await Scalar(source, "SELECT count(*) FROM messages"));
        });
    }

    [PostgresFact]
    public async Task QueueAndWritesRespectExactAssignmentEnabledStatusAndPagination()
    {
        await WithDatabase(async (source, _) =>
        {
            var admin = new TestOperator(IsAdministrator: true);
            var alice = new TestOperator("alice", "issuer-a");
            var other = new TestOperator("alice", "issuer-b");
            var directory = new PostgresOperatorDirectory(source, admin);
            await directory.SetAsync(alice.Subject, alice.Issuer, true, default);
            await directory.SetAsync(other.Subject, other.Issuer, true, default);
            var first = await Conversation(source, admin);
            var second = await Conversation(source, admin);
            var adminStore = new PostgresHumanHandoffs(source, admin);
            await adminStore.RequestAsync(first, "citizen_request", default);
            await adminStore.RequestAsync(second, "out_of_scope", default);
            await new PostgresConversationAssignments(source, admin).SetAsync(first, alice.Subject, alice.Issuer, default);
            var aliceStore = new PostgresHumanHandoffs(source, alice);
            Assert.Equal(first, Assert.Single(await aliceStore.ListOpenAsync(null, 50, default)).ConversationId);
            Assert.Null(await aliceStore.GetAsync(second, default));
            Assert.Equal(HandoffResultKind.NotFound, (await aliceStore.RequestAsync(second, "citizen_request", default)).Kind);
            Assert.Equal(HandoffResultKind.NotFound, (await aliceStore.TransitionAsync(second, "in_progress", 1, default)).Kind);
            Assert.Empty(await new PostgresHumanHandoffs(source, other).ListOpenAsync(null, 50, default));
            var page1 = Assert.Single(await adminStore.ListOpenAsync(null, 1, default));
            var page2 = Assert.Single(await adminStore.ListOpenAsync(page1.ConversationId, 1, default));
            Assert.NotEqual(page1.ConversationId, page2.ConversationId);
            Assert.Empty(await adminStore.ListOpenAsync(page2.ConversationId, 1, default));
            Assert.Equal(HandoffResultKind.Success, (await aliceStore.TransitionAsync(first, "in_progress", 1, default)).Kind);
            await directory.SetAsync(alice.Subject, alice.Issuer, false, default);
            Assert.Empty(await aliceStore.ListOpenAsync(null, 50, default));
            Assert.Null(await aliceStore.GetAsync(first, default));
            Assert.Equal(HandoffResultKind.NotFound, (await aliceStore.TransitionAsync(first, "closed", 2, default)).Kind);
        });
    }

    [PostgresFact]
    public async Task FailedAuditRollsBackCreationAndTransition()
    {
        await WithDatabase(async (source, _) =>
        {
            var admin = new TestOperator(IsAdministrator: true);
            var id = await Conversation(source, admin);
            var invalid = new PostgresHumanHandoffs(source, new TestOperator(new string('x', 257), IsAdministrator: true));
            await Assert.ThrowsAsync<PostgresException>(() => invalid.RequestAsync(id, "missing_evidence", default));
            Assert.Equal(0L, await Scalar(source, "SELECT count(*) FROM human_handoffs"));
            var store = new PostgresHumanHandoffs(source, admin);
            await store.RequestAsync(id, "missing_evidence", default);
            await Assert.ThrowsAsync<PostgresException>(() => invalid.TransitionAsync(id, "in_progress", 1, default));
            var entry = (await store.GetAsync(id, default))!;
            Assert.Equal("pending", entry.State);
            Assert.Equal(1, entry.Version);
            Assert.Equal(0L, await Scalar(source, "SELECT count(*) FROM human_handoff_events WHERE action = 'in_progress'"));
        });
    }

    [Theory]
    [InlineData("persona")]
    [InlineData(" OPERADOR ")]
    [InlineData("atención humana")]
    [InlineData("atencion humana")]
    [InlineData("hablar con una persona")]
    public void ExplicitHumanRequestPreservesEveryCaptureStep(string message)
    {
        var today = new DateOnly(2026, 11, 8);
        foreach (var step in new[] { "issue", "borough", "neighborhood", "intersection", "date", "review", "ready" })
        {
            var state = new CollectionIntake(Step: step, Material: "basura", Neighborhood: "Astoria");
            Assert.Equal(state, state.Advance(message, today));
            var turn = CollectionIntakeFlow.Advance(state, message, today);
            Assert.Equal(state, turn.State);
            Assert.Equal("citizen_request", turn.HandoffReason);
            Assert.Null(turn.EvidenceId);
            Assert.Contains("no inicia una conversación en vivo", turn.Response);
        }
        Assert.False(HumanHandoff.IsRequest("no quiero hablar con una persona"));
        Assert.False(HumanHandoff.IsRequest("La persona vive en Astoria"));
    }

    [PostgresFact]
    public async Task ChatRequestsAreAtomicPreserveProgressAndReopenOnlyClosedHandoffs()
    {
        await WithDatabase(async (source, _) =>
        {
            var actor = new TestOperator(IsAdministrator: true);
            var chat = new ConversationService(new PostgresConversationStore(source, actor));
            var first = (await chat.SendAsync("basura", null, default))!;
            var id = first.ConversationId;
            await chat.SendAsync("Queens", id, default);
            var before = await Scalar(source, "SELECT state::text FROM collection_intakes");
            await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => chat.SendAsync("persona", id, default)));
            Assert.Equal(before, await Scalar(source, "SELECT state::text FROM collection_intakes"));
            var handoffs = new PostgresHumanHandoffs(source, actor);
            var entry = (await handoffs.GetAsync(id, default))!;
            Assert.Equal("citizen_request", entry.Reason);
            Assert.Equal(1, entry.Version);
            Assert.Equal(1L, await Scalar(source, "SELECT count(*) FROM human_handoff_events WHERE action='requested'"));
            await handoffs.TransitionAsync(id, "in_progress", 1, default);
            await chat.SendAsync("persona", id, default);
            Assert.Equal("in_progress", (await handoffs.GetAsync(id, default))!.State);
            await handoffs.TransitionAsync(id, "closed", 2, default);
            var messagesBefore = await Scalar(source, "SELECT count(*) FROM messages");
            await Scalar(source, "ALTER TABLE human_handoff_events ADD CONSTRAINT fail_request CHECK(false) NOT VALID");
            await Assert.ThrowsAsync<PostgresException>(() => chat.SendAsync("persona", id, default));
            Assert.Equal(messagesBefore, await Scalar(source, "SELECT count(*) FROM messages"));
            Assert.Equal("closed", await Scalar(source, "SELECT state FROM human_handoffs"));
            await Scalar(source, "ALTER TABLE human_handoff_events DROP CONSTRAINT fail_request");
            await chat.SendAsync("persona", id, default);
            entry = (await handoffs.GetAsync(id, default))!;
            Assert.Equal("pending", entry.State);
            Assert.Equal(4, entry.Version);
            Assert.Contains("intersección", (await chat.SendAsync("Astoria", id, default))!.Response);
        });
    }

    private static async Task<Guid> Conversation(NpgsqlDataSource source, TestOperator actor)
    {
        var id = Guid.NewGuid();
        Assert.True(await new PostgresConversationStore(source, actor).AppendExchangeAsync(id, true, "consulta sintética", "respuesta sintética", default));
        return id;
    }

    private static async Task<object?> Scalar(NpgsqlDataSource source, string sql)
    {
        await using var command = source.CreateCommand(sql);
        return await command.ExecuteScalarAsync();
    }

    private static async Task WithDatabase(Func<NpgsqlDataSource, string, Task> test)
    {
        var connection = Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!;
        await using var admin = NpgsqlDataSource.Create(connection);
        var schema = "handoff_" + Guid.NewGuid().ToString("N");
        await Scalar(admin, $"CREATE SCHEMA {schema}");
        try
        {
            var isolated = new NpgsqlConnectionStringBuilder(connection) { SearchPath = schema }.ConnectionString;
            await using var source = NpgsqlDataSource.Create(isolated);
            await new DatabaseMigrator(source).MigrateAsync();
            await new DatabaseMigrator(source).MigrateAsync();
            Assert.True(await new PostgresReadiness(source).IsReadyAsync(default));
            await test(source, isolated);
        }
        finally { await Scalar(admin, $"DROP SCHEMA {schema} CASCADE"); }
    }
}
