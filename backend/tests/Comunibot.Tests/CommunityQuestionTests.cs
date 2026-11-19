using Comunibot.Application.Conversations;
using Comunibot.Application.Knowledge;
using Comunibot.Domain.Conversations;
using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Tests;

public sealed class CommunityQuestionTests
{
    [Fact]
    public void CatalogContainsFiftyValidQuestionsAndEveryQuestionIsReachable()
    {
        Assert.Equal(50, CommunityQuestions.All.Count);
        Assert.Equal(50, CommunityQuestions.All.Select(q => q.Id).Distinct().Count());
        Assert.Equal(10, CommunityQuestions.All.GroupBy(q => q.TopicNumber).Count());
        foreach (var q in CommunityQuestions.All)
        {
            Assert.True(q.Document.IsValid(), q.Id);
            Assert.Equal(q.Id, CommunityQuestions.Find(q.Question)?.Id);
            Assert.Equal(q.Id, CommunityQuestions.Find(q.Id)?.Id);
            Assert.Equal(q.Id, CommunityQuestions.Find($"{q.TopicNumber}.{int.Parse(q.Id[^2..])}")?.Id);
            foreach (var alias in q.Aliases) Assert.Equal(q.Id, CommunityQuestions.Find(alias)?.Id);
        }
    }

    [Fact]
    public void EveryTopicNameAndNumberOpensItsFiveQuestions()
    {
        foreach (var group in CommunityQuestions.All.GroupBy(q => q.TopicNumber))
            foreach (var input in new[] {group.Key.ToString(), group.First().Topic})
            {
                var turn = CollectionIntakeFlow.Advance(new(),input,DateOnly.FromDateTime(DateTime.UtcNow));
                Assert.Contains($"{group.Key}.1",turn.Response);
                Assert.Contains($"{group.Key}.5",turn.Response);
                Assert.Null(turn.EvidenceId);
            }
    }

    [Fact]
    public void MenuAndInformationalAnswersPreserveCaptureAndRequireMatchingCurrentApproval()
    {
        var current = new CollectionIntake("intersection", "basura", "Astoria");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var q = CommunityQuestions.All[0];
        var evidence = new KnowledgeEntry(Guid.NewGuid(), q.Document with {ReviewBy = today}, "approved", 2);
        Assert.Equal(current, CollectionIntakeFlow.Advance(current, "temas", today).State);
        var turn = CollectionIntakeFlow.Advance(current, "1.1", today, evidence);
        Assert.Equal(current, turn.State);
        Assert.Equal(evidence.Id, turn.EvidenceId);
        Assert.Contains(evidence.Document.Guidance, turn.Response);
        Assert.DoesNotContain("BORRADOR PARA REVISIÓN", turn.Response);
        foreach (var invalid in new KnowledgeEntry?[] {null, evidence with {State="draft"}, evidence with {State="withdrawn"},
            evidence with {Document=evidence.Document with {ReviewBy=today.AddDays(-1)}},
            evidence with {Document=evidence.Document with {Material="basura"}}})
        {
            turn = CollectionIntakeFlow.Advance(current, "1.1", today, invalid);
            Assert.Equal("missing_evidence", turn.HandoffReason);
            Assert.Null(turn.EvidenceId);
            Assert.DoesNotContain(evidence.Document.Guidance, turn.Response);
        }
    }

    [Theory]
    [InlineData("  NO TENGO CALEFACCIÓN!!! ", "faq-01-05")]
    [InlineData("hay un bache", "faq-05-01")]
    [InlineData("busco trabajo", "faq-08-01")]
    public void RecognizesAccentsCaseAndAliases(string input, string id)
        => Assert.Equal(id, CommunityQuestions.Find(input)?.Id);

    [Fact]
    public void BroadOrAmbiguousQueriesSuggestInsteadOfInventingAnAnswer()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var turn = CollectionIntakeFlow.Advance(new(), "necesito ayuda con vivienda", today);
        Assert.Contains("1.1", turn.Response);
        Assert.Null(turn.EvidenceId);
        turn = CollectionIntakeFlow.Advance(new(), "vivienda y empleo", today);
        Assert.Contains("varios temas", turn.Response);
        Assert.Null(turn.EvidenceId);
        Assert.Null(CommunityQuestions.Find("no necesito trabajo"));
    }

    [PostgresFact]
    public async Task AllAnswersArePersistedCitedAndExcludedFromDraftApproval()
    {
        await InDatabase(async source => {
            var actor = new TestOperator(IsAdministrator:true);
            var knowledge = new PostgresCuratedKnowledge(source, actor);
            var chat = new ConversationService(new PostgresConversationStore(source, actor));
            var id = (await chat.SendAsync("basura", null, default))!.ConversationId;
            await chat.SendAsync("Queens", id, default);
            foreach (var q in CommunityQuestions.All)
            {
                var doc = q.Document with {ReviewBy=DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30)};
                var entry = await knowledge.CreateAsync(doc, default);
                var pending = (await chat.SendAsync(q.Id, id, default))!;
                Assert.DoesNotContain(doc.Guidance, pending.Response);
                Assert.Equal(KnowledgeResultKind.Success, (await knowledge.ReviewAsync(entry.Id,"approved",1,default)).Kind);
                var answer = (await chat.SendAsync(q.Question, id, default))!;
                Assert.Contains(doc.Guidance, answer.Response);
                Assert.Contains(doc.SourceUrl, answer.Response);
                Assert.Contains(entry.Id.ToString(), answer.Response);
            }
            await using var count = source.CreateCommand("SELECT count(*) FROM message_knowledge");
            Assert.Equal(50L, await count.ExecuteScalarAsync());
            Assert.Null(await new PostgresLocalDraftReviews(source,actor).GetAsync(id,default));
            Assert.Contains("intersección", (await chat.SendAsync("Astoria",id,default))!.Response);
            await using var outbox = source.CreateCommand("SELECT count(*) FROM whatsapp_outbox");
            Assert.Equal(0L, await outbox.ExecuteScalarAsync());
        });
    }

    [PostgresFact]
    public async Task WithdrawnOrExpiredAnswersDoNotLeakAndHistoricalCitationsRemain()
    {
        await InDatabase(async source => {
            var actor = new TestOperator(IsAdministrator:true);
            var knowledge = new PostgresCuratedKnowledge(source, actor);
            var chat = new ConversationService(new PostgresConversationStore(source, actor));
            var q = CommunityQuestions.All[0];
            var entry = await knowledge.CreateAsync(q.Document with {ReviewBy=DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30)},default);
            await knowledge.ReviewAsync(entry.Id,"approved",1,default);
            var first = (await chat.SendAsync("1.1",null,default))!;
            await using(var expire = source.CreateCommand("UPDATE knowledge_revisions SET review_by = DATE '2000-01-01'")) await expire.ExecuteNonQueryAsync();
            Assert.DoesNotContain(entry.Document.Guidance,(await chat.SendAsync("1.1",first.ConversationId,default))!.Response);
            await knowledge.ReviewAsync(entry.Id,"withdrawn",2,default);
            Assert.DoesNotContain(entry.Document.Guidance,(await chat.SendAsync("1.1",first.ConversationId,default))!.Response);
            Assert.Equal("missing_evidence",(await new PostgresHumanHandoffs(source,actor).GetAsync(first.ConversationId,default))!.Reason);
            await using var count = source.CreateCommand("SELECT count(*) FROM message_knowledge");
            Assert.Equal(1L,await count.ExecuteScalarAsync());
        });
    }

    private static async Task InDatabase(Func<NpgsqlDataSource,Task> action)
    {
        var connection = Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!;
        await using var admin = NpgsqlDataSource.Create(connection);
        var schema = "faq_"+Guid.NewGuid().ToString("N");
        await using(var create = admin.CreateCommand($"CREATE SCHEMA {schema}")) await create.ExecuteNonQueryAsync();
        try {
            await using var source = NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(connection){SearchPath=schema}.ConnectionString);
            await new DatabaseMigrator(source).MigrateAsync();
            await new DatabaseMigrator(source).MigrateAsync();
            Assert.True(await new PostgresReadiness(source).IsReadyAsync(default));
            await action(source);
        }
        finally {await using var drop = admin.CreateCommand($"DROP SCHEMA {schema} CASCADE");await drop.ExecuteNonQueryAsync();}
    }
}
