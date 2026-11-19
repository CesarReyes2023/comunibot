using Comunibot.Application.Conversations;
using Comunibot.Application.Knowledge;
using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Tests;

public sealed class CuratedKnowledgeTests
{
    private static KnowledgeDraft Document(string material = "basura") => new(material, "Fuente sintética de prueba",
        "https://example.org/source", "Orientación sintética revisada para esta prueba.", "Destinatario sintético",
        "https://example.org/contact", DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30));

    [Theory]
    [InlineData("http://example.org/source")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://user:password@example.org/")]
    public void InvalidSourceUrlsCannotBeStored(string url)
        => Assert.False((Document() with { SourceUrl = url }).IsValid());

    [PostgresFact]
    public async Task DraftApprovalWithdrawalAndCitationsFollowTheConversationTransaction()
    {
        await InDatabase(async source =>
        {
            var actor = new TestOperator(IsAdministrator: true);
            var knowledge = new PostgresCuratedKnowledge(source, actor);
            var store = new PostgresConversationStore(source, actor);
            var chat = new ConversationService(store);
            var draft = await knowledge.CreateAsync(Document(), default);
            var id = (await chat.SendAsync("basura", null, default))!.ConversationId;
            foreach (var input in new[] { "Queens", "Astoria", "31st Ave y 35th St", "2026-01-15" })
                await chat.SendAsync(input, id, default);
            Assert.DoesNotContain(draft.Document.Guidance, (await chat.SendAsync("confirmar", id, default))!.Response);
            var handoffs = new PostgresHumanHandoffs(source, actor);
            Assert.Equal("missing_evidence", (await handoffs.GetAsync(id, default))!.Reason);
            Assert.Equal(0, await Count(source, "message_knowledge"));
            var approved = await knowledge.ReviewAsync(draft.Id, "approved", 1, default);
            Assert.Equal(KnowledgeResultKind.Success, approved.Kind);
            Assert.Equal(KnowledgeResultKind.Conflict, (await knowledge.ReviewAsync(draft.Id, "withdrawn", 1, default)).Kind);
            var response = (await chat.SendAsync("ver borrador", id, default))!.Response;
            Assert.Contains(draft.Document.Guidance, response);
            Assert.Contains(draft.Document.ContactUrl, response);
            Assert.Contains(draft.Id.ToString(), response);
            Assert.Contains("No enviado", response);
            Assert.Equal(1, await Count(source, "message_knowledge"));
            await Assert.ThrowsAsync<PostgresException>(() => store.AppendGuidedExchangeAsync(id, false, "prueba",
                (state, evidence) => new(state, new string('x', 4001), evidence!.Id), default));
            Assert.Equal(1, await Count(source, "message_knowledge"));
            Assert.Equal(14, (await store.GetAsync(id, default))!.Messages.Count);
            await handoffs.TransitionAsync(id, "in_progress", 1, default);
            await handoffs.TransitionAsync(id, "closed", 2, default);
            await knowledge.ReviewAsync(draft.Id, "withdrawn", 2, default);
            response = (await chat.SendAsync("ver borrador", id, default))!.Response;
            Assert.DoesNotContain(draft.Document.Guidance, response);
            Assert.Contains("cola de revisión humana", response);
            Assert.Equal("pending", (await handoffs.GetAsync(id, default))!.State);
            Assert.Equal(4, (await handoffs.GetAsync(id, default))!.Version);
            Assert.Equal(1, await Count(source, "message_knowledge")); // Historical citation is preserved.
            Assert.Equal(3, await Count(source, "knowledge_events"));
            Assert.Equal(KnowledgeResultKind.Conflict, (await knowledge.ReviewAsync(draft.Id, "approved", 3, default)).Kind);
        });
    }

    [PostgresFact]
    public async Task ConcurrentReviewsKeepOneApprovedRevisionAndExcludeExpiredAndOtherMaterials()
    {
        await InDatabase(async source =>
        {
            var actor = new TestOperator(IsAdministrator: true);
            var knowledge = new PostgresCuratedKnowledge(source, actor);
            var a = await knowledge.CreateAsync(Document(), default);
            var b = await knowledge.CreateAsync(Document() with { Guidance = "Segunda revisión sintética." }, default);
            var results = await Task.WhenAll(knowledge.ReviewAsync(a.Id, "approved", 1, default), knowledge.ReviewAsync(b.Id, "approved", 1, default));
            Assert.All(results, result => Assert.Equal(KnowledgeResultKind.Success, result.Kind));
            var entries = await knowledge.ListAsync(null, 100, default);
            var active = Assert.Single(entries, entry => entry.State == "approved");
            Assert.Single(entries, entry => entry.State == "withdrawn");
            var expired = await knowledge.CreateAsync(Document() with { ReviewBy = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1) }, default);
            Assert.Equal(KnowledgeResultKind.Conflict, (await knowledge.ReviewAsync(expired.Id, "approved", 1, default)).Kind);
            var store = new PostgresConversationStore(source, actor);
            await store.AppendGuidedExchangeAsync(Guid.NewGuid(), true, "prueba", (_, evidence) =>
            {
                Assert.Null(evidence);
                return new(new("ready", "reciclaje"), "prueba");
            }, default);
            var id = Guid.NewGuid();
            await store.AppendGuidedExchangeAsync(id, true, "prueba", (_, _) => new(new("ready", "reciclaje"), "prueba"), default);
            await store.AppendGuidedExchangeAsync(id, false, "prueba", (state, evidence) =>
            {
                Assert.Null(evidence); // Approved garbage source cannot answer recycling.
                return new(state with { Material = "basura" }, "prueba");
            }, default);
            // Simulate time passing without changing the machine clock.
            await Execute(source, "UPDATE knowledge_revisions SET review_by = DATE '2000-01-01' WHERE state = 'approved'");
            await store.AppendGuidedExchangeAsync(id, false, "prueba", (state, evidence) =>
            {
                Assert.Null(evidence);
                return new(state, "prueba");
            }, default);
            Assert.NotNull(active);
        });
    }

    [PostgresFact]
    public async Task UnauthorizedCuratorsAndFailedWritesLeaveNoKnowledgeOrHandoff()
    {
        await InDatabase(async source =>
        {
            var denied = new PostgresCuratedKnowledge(source, new TestOperator());
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => denied.CreateAsync(Document(), default));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => denied.ListAsync(null, 50, default));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => denied.ReviewAsync(Guid.NewGuid(), "approved", 1, default));
            var store = new PostgresConversationStore(source, new TestOperator(IsAdministrator: true));
            await Assert.ThrowsAsync<PostgresException>(() => store.AppendGuidedExchangeAsync(Guid.NewGuid(), true, "prueba",
                (_, _) => new(new("ready", "basura"), new string('x', 4001), null, "missing_evidence"), default));
            Assert.Equal(0, await Count(source, "human_handoffs"));
            Assert.Equal(0, await Count(source, "human_handoff_events"));
            Assert.Equal(0, await Count(source, "knowledge_revisions"));
            Assert.Equal(0, await Count(source, "messages"));
        });
    }

    private static async Task InDatabase(Func<NpgsqlDataSource, Task> action)
    {
        var connection = Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!;
        await using var admin = NpgsqlDataSource.Create(connection);
        var schema = "knowledge_" + Guid.NewGuid().ToString("N");
        await Execute(admin, $"CREATE SCHEMA {schema}");
        try
        {
            await using var source = NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(connection) { SearchPath = schema }.ConnectionString);
            await new DatabaseMigrator(source).MigrateAsync();
            await new DatabaseMigrator(source).MigrateAsync();
            Assert.True(await new PostgresReadiness(source).IsReadyAsync(default));
            await action(source);
        }
        finally { await Execute(admin, $"DROP SCHEMA {schema} CASCADE"); }
    }

    private static async Task Execute(NpgsqlDataSource source, string sql)
    {
        await using var command = source.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }
    private static async Task<long> Count(NpgsqlDataSource source, string table)
    {
        await using var command = source.CreateCommand($"SELECT count(*) FROM {table}");
        return (long)(await command.ExecuteScalarAsync())!;
    }
}
