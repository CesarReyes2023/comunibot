using Comunibot.Application.Conversations;
using Comunibot.Application.Knowledge;
using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Tests;

public sealed class LocalDraftReviewTests
{
    [PostgresFact]
    public async Task ApprovalBindsContentAndVersionAndCanBeRevokedWithoutEnablingSend()
    {
        await InDatabase(async (source, id, _) =>
        {
            var store = new PostgresLocalDraftReviews(source, new TestOperator(IsAdministrator: true));
            var draft = (await store.GetAsync(id, default))!;
            Assert.Equal("pending", draft.State);
            Assert.Contains("BORRADOR", draft.Content);
            Assert.Equal(DraftReviewResultKind.Conflict, (await store.DecideAsync(id, draft.MessageSequence, new string('A', 64), 0, "approved", default)).Kind);
            var results = await Task.WhenAll(Decide(store, id, draft, "approved"), Decide(store, id, draft, "rejected"));
            Assert.Single(results, result => result.Kind == DraftReviewResultKind.Success);
            Assert.Single(results, result => result.Kind == DraftReviewResultKind.Conflict);
            var current = (await store.GetAsync(id, default))!;
            Assert.False(current.CanSend);
            Assert.Equal("local_operator_test", current.ApprovalScope);
            Assert.Equal(1, current.Version);
            Assert.Equal(current.State == "approved", current.ApprovalEffective);
            if (current.State == "approved")
            {
                var revoked = await Decide(store, id, current, "revoked");
                Assert.Equal("revoked", revoked.Review!.State);
                Assert.False(revoked.Review.ApprovalEffective);
                Assert.Equal(DraftReviewResultKind.Conflict, (await Decide(store, id, revoked.Review, "approved")).Kind);
            }
        });
    }

    [PostgresFact]
    public async Task NewMessagesAndWithdrawnEvidenceInvalidateApprovalAndRespectAccess()
    {
        await InDatabase(async (source, id, evidence) =>
        {
            var actor = new TestOperator(IsAdministrator: true);
            var store = new PostgresLocalDraftReviews(source, actor);
            var draft = (await store.GetAsync(id, default))!;
            Assert.Equal(DraftReviewResultKind.Success, (await Decide(store, id, draft, "approved")).Kind);
            var knowledge = new PostgresCuratedKnowledge(source, actor);
            await knowledge.ReviewAsync(evidence, "withdrawn", 2, default);
            var current = (await store.GetAsync(id, default))!;
            Assert.False(current.EvidenceAvailable);
            Assert.False(current.ApprovalEffective);
            await new ConversationService(new PostgresConversationStore(source, actor)).SendAsync("reiniciar", id, default);
            Assert.False((await store.GetAsync(id, default))!.IsCurrent);
            var stranger = new PostgresLocalDraftReviews(source, new TestOperator("stranger"));
            Assert.Null(await stranger.GetAsync(id, default));
            Assert.Equal(DraftReviewResultKind.NotFound, (await Decide(stranger, id, current, "revoked")).Kind);
            Assert.Equal(DraftReviewResultKind.Success, (await Decide(store, id, current, "revoked")).Kind);
        });
    }

    [PostgresFact]
    public async Task StaleDraftCannotBeApprovedAndNewDraftStartsWithoutInheritedApproval()
    {
        await InDatabase(async (source, id, _) =>
        {
            var actor = new TestOperator(IsAdministrator: true);
            var store = new PostgresLocalDraftReviews(source, actor);
            var chat = new ConversationService(new PostgresConversationStore(source, actor));
            var draft = (await store.GetAsync(id, default))!;
            await chat.SendAsync("ver borrador", id, default);
            Assert.Equal(DraftReviewResultKind.Conflict, (await Decide(store, id, draft, "approved")).Kind);
            var fresh = (await store.GetAsync(id, default))!;
            Assert.NotEqual(draft.MessageSequence, fresh.MessageSequence);
            Assert.Equal(0, fresh.Version);
            Assert.Equal("pending", fresh.State);
            await Execute(source, "UPDATE knowledge_revisions SET review_by = DATE '2000-01-01'");
            Assert.Equal(DraftReviewResultKind.Conflict, (await Decide(store, id, fresh, "approved")).Kind);
        });
    }

    private static Task<DraftReviewResult> Decide(ILocalDraftReviews store, Guid id, LocalDraftReview draft, string decision) =>
        store.DecideAsync(id, draft.MessageSequence, draft.ContentHash, draft.Version, decision, default);

    private static async Task InDatabase(Func<NpgsqlDataSource, Guid, Guid, Task> action)
    {
        var connection = Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!;
        await using var admin = NpgsqlDataSource.Create(connection);
        var schema = "draftreview_" + Guid.NewGuid().ToString("N");
        await Execute(admin, $"CREATE SCHEMA {schema}");
        try
        {
            await using var source = NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(connection) { SearchPath = schema }.ConnectionString);
            await new DatabaseMigrator(source).MigrateAsync();
            await new DatabaseMigrator(source).MigrateAsync();
            var actor = new TestOperator(IsAdministrator: true);
            var knowledge = new PostgresCuratedKnowledge(source, actor);
            var entry = await knowledge.CreateAsync(new KnowledgeDraft("basura", "Synthetic test source", "https://example.org/source",
                "Synthetic guidance", "Synthetic recipient", "https://example.org/contact", DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3)), default);
            await knowledge.ReviewAsync(entry.Id, "approved", 1, default);
            var chat = new ConversationService(new PostgresConversationStore(source, actor));
            var id = (await chat.SendAsync("basura", null, default))!.ConversationId;
            foreach (var message in new[] { "Queens", "Astoria", "31st Ave y 35th St", "2026-01-15", "confirmar" })
                await chat.SendAsync(message, id, default);
            await action(source, id, entry.Id);
        }
        finally { await Execute(admin, $"DROP SCHEMA {schema} CASCADE"); }
    }

    private static async Task Execute(NpgsqlDataSource source, string sql)
    {
        await using var command = source.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }
}
