using Comunibot.Application.Knowledge;
using Comunibot.Application.Messaging;
using Comunibot.Domain.Conversations;
using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Tests.WhatsApp;

[Collection("WhatsApp database consumer")]
public sealed class WhatsAppSubmissionAuthorizationTests
{
    [Theory]
    [InlineData("autorizo",false)]
    [InlineData("autorizo envio invalid",false)]
    [InlineData("autorizo envio 00000000-0000-0000-0000-000000000000",false)]
    [InlineData("AUTORIZO ENVIO 11111111-1111-1111-1111-111111111111",true)]
    [InlineData("revoco envio 11111111-1111-1111-1111-111111111111",true)]
    [InlineData("rechazo envio 11111111-1111-1111-1111-111111111111",true)]
    public void CommandsRequireAnExplicitOffer(string text,bool valid)
        => Assert.Equal(valid,SubmissionAuthorization.Parse(text) is not null);

    [PostgresFact]
    public async Task ExactOfferRequiresReviewConsentFreshContextAndEvidenceAndSupportsRevocation()
    {
        var connection=Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!;
        await using var database=NpgsqlDataSource.Create(connection);
        var schema="submission_"+Guid.NewGuid().ToString("N");
        await Execute(database,$"CREATE SCHEMA {schema}");
        try
        {
            await using var source=NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(connection){SearchPath=schema}.ConnectionString);
            await new DatabaseMigrator(source).MigrateAsync();
            var actor=new TestOperator(IsAdministrator:true);
            var knowledge=new PostgresCuratedKnowledge(source,actor);
            var entry=await knowledge.CreateAsync(new KnowledgeDraft("basura","Synthetic source","https://example.org/source","Synthetic guidance","Synthetic recipient","https://example.org/contact",DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1)),default);
            await knowledge.ReviewAsync(entry.Id,"approved",1,default);
            var inbox=new PostgresWhatsAppInbox(source);
            var processor=new ProcessWhatsAppInbox(new PostgresWhatsAppProcessingStore(source,guidedIntakeEnabled:true));
            var index=0;
            async Task Send(string text,string sender="sender")
            {
                var message=new InboundWhatsAppMessage("phone","submission-"+index++,sender,DateTime.UtcNow,"text",text);
                await inbox.StoreAsync([message],default);
                Assert.True(await processor.ExecuteAsync(default));
                await inbox.StoreAsync([message],default);
                Assert.False(await processor.ExecuteAsync(default));
            }
            await Send("hola");await Send("acepto datos");
            foreach(var text in new[]{"basura","Queens","Astoria","31st Ave y 35th St","2026-01-15","confirmar"})await Send(text);
            await Send("autorizar borrador"); // No operator review: no offer.
            Assert.Equal(0L,await Scalar(source,"SELECT count(*) FROM citizen_submission_offers"));
            var conversation=(Guid)(await Scalar(source,"SELECT conversation_id FROM whatsapp_conversations WHERE sender_id='sender'"))!;
            var reviews=new PostgresLocalDraftReviews(source,actor);
            async Task<Guid> Offer()
            {
                await Send("ver borrador");
                var review=await reviews.GetAsync(conversation,default);
                Assert.NotNull(review);
                await reviews.DecideAsync(conversation,review.MessageSequence,review.ContentHash,review.Version,"approved",default);
                await Send("autorizar borrador");
                return (Guid)(await Scalar(source,"SELECT id FROM citizen_submission_offers ORDER BY created_at DESC LIMIT 1"))!;
            }
            var offer=await Offer();
            Assert.Contains("Synthetic recipient",(string)(await Scalar(source,"SELECT content FROM messages ORDER BY sequence DESC LIMIT 1"))!);
            // Another sender cannot use the offer even after accepting their own notice.
            await Send("hola","other");await Send("acepto datos","other");await Send($"autorizo envio {offer:D}","other");
            Assert.Equal(0L,await Scalar(source,"SELECT count(*) FROM citizen_submission_decisions"));
            await Send($"autorizo envio {offer:D}");
            Assert.Equal("approved",await Scalar(source,"SELECT decision FROM citizen_submission_decisions ORDER BY id DESC LIMIT 1"));
            await Send($"autorizo envio {offer:D}");
            Assert.Equal(1L,await Scalar(source,"SELECT count(*) FROM citizen_submission_decisions"));
            await Send($"revoco envio {offer:D}");
            Assert.Equal("revoked",await Scalar(source,"SELECT decision FROM citizen_submission_decisions ORDER BY id DESC LIMIT 1"));
            offer=await Offer();
            await Send("temas"); // Any intervening turn invalidates confirmation of that preview.
            await Send($"autorizo envio {offer:D}");
            Assert.Equal(2L,await Scalar(source,"SELECT count(*) FROM citizen_submission_decisions"));
            offer=await Offer();
            await Send($"rechazo envio {offer:D}");
            Assert.Equal("rejected",await Scalar(source,"SELECT decision FROM citizen_submission_decisions ORDER BY id DESC LIMIT 1"));
            offer=await Offer();
            await inbox.StoreAsync([new("phone","rollback-auth","sender",DateTime.UtcNow,"text",$"autorizo envio {offer:D}")],default);
            await Execute(source,"ALTER TABLE whatsapp_processing_events ADD CONSTRAINT fail_authorization CHECK(false) NOT VALID");
            await Assert.ThrowsAsync<PostgresException>(()=>processor.ExecuteAsync(default));
            Assert.Equal(3L,await Scalar(source,"SELECT count(*) FROM citizen_submission_decisions"));
            await Execute(source,"ALTER TABLE whatsapp_processing_events DROP CONSTRAINT fail_authorization");
            Assert.True(await processor.ExecuteAsync(default));
            Assert.Equal(4L,await Scalar(source,"SELECT count(*) FROM citizen_submission_decisions"));
            offer=await Offer();
            await knowledge.ReviewAsync(entry.Id,"withdrawn",2,default);
            await Send($"autorizo envio {offer:D}");
            Assert.Equal(4L,await Scalar(source,"SELECT count(*) FROM citizen_submission_decisions"));
            Assert.Equal(0L,await Scalar(source,"SELECT count(*) FROM whatsapp_outbox"));
        }
        finally {await Execute(database,$"DROP SCHEMA {schema} CASCADE");}
    }
    private static async Task Execute(NpgsqlDataSource source,string sql){await using var c=source.CreateCommand(sql);await c.ExecuteNonQueryAsync();}
    private static async Task<object?> Scalar(NpgsqlDataSource source,string sql){await using var c=source.CreateCommand(sql);return await c.ExecuteScalarAsync();}
}
