using Comunibot.Infrastructure.Persistence;
using Npgsql;
namespace Comunibot.Tests;
public sealed class ConversationListTests
{
    [PostgresFact]
    public async Task PaginationRespectsExactIdentityDisablingAndReassignment()
    {
        await InDatabase(async source => {
            var admin = new TestOperator(IsAdministrator:true);
            var store = new PostgresConversationStore(source,admin);
            var directory = new PostgresOperatorDirectory(source,admin);
            await directory.SetAsync("alice","issuer-a",true,default);
            await directory.SetAsync("alice","issuer-b",true,default);
            var ids = new[] {Guid.Parse("10000000-0000-4000-8000-000000000001"),Guid.Parse("20000000-0000-4000-8000-000000000002"),Guid.Parse("30000000-0000-4000-8000-000000000003")};
            foreach(var id in ids) await store.AppendExchangeAsync(id,true,"Synthetic private question","Synthetic answer",default);
            var assignments = new PostgresConversationAssignments(source,admin);
            await assignments.SetAsync(ids[0],"alice","issuer-a",default);
            await assignments.SetAsync(ids[1],"alice","issuer-b",default);
            await assignments.SetAsync(ids[2],null,null,default);
            var page = await store.ListAsync(null,2,default);
            Assert.Equal(ids.Take(2),page.Select(x=>x.Id));
            Assert.All(page,x=>{Assert.Equal(2,x.MessageCount);Assert.NotNull(x.LastMessageAt);});
            Assert.Equal(ids[2],Assert.Single(await store.ListAsync(page[^1].Id,2,default)).Id);
            Assert.Empty(await store.ListAsync(ids[2],2,default));
            var alice = new PostgresConversationStore(source,new TestOperator("alice","issuer-a"));
            Assert.Equal(ids[0],Assert.Single(await alice.ListAsync(null,100,default)).Id);
            Assert.Equal(ids[1],Assert.Single(await new PostgresConversationStore(source,new TestOperator("alice","issuer-b")).ListAsync(null,100,default)).Id);
            await assignments.SetAsync(ids[0],null,null,default);
            Assert.Empty(await alice.ListAsync(null,100,default));
            await assignments.SetAsync(ids[0],"alice","issuer-a",default);
            await directory.SetAsync("alice","issuer-a",false,default);
            Assert.Empty(await alice.ListAsync(null,100,default));
            Assert.Empty(await new PostgresConversationStore(source,new TestOperator("unknown")).ListAsync(null,100,default));
            Assert.Equal(3,(await store.ListAsync(null,100,default)).Count);
        });
    }
    [PostgresFact]
    public async Task InvalidPaginationAndFailedAuditCannotReturnAnUnauditedPage()
    {
        await InDatabase(async source => {
            var store = new PostgresConversationStore(source,new TestOperator(IsAdministrator:true));
            foreach(var limit in new[]{0,101}) await Assert.ThrowsAsync<ArgumentException>(()=>store.ListAsync(null,limit,default));
            await Assert.ThrowsAsync<ArgumentException>(()=>store.ListAsync(Guid.Empty,20,default));
            await store.AppendExchangeAsync(Guid.NewGuid(),true,"Synthetic question","Synthetic answer",default);
            await using(var reject=source.CreateCommand("ALTER TABLE audit_events ADD CONSTRAINT reject_read CHECK (action <> 'conversation.read') NOT VALID")) await reject.ExecuteNonQueryAsync();
            await Assert.ThrowsAsync<PostgresException>(()=>store.ListAsync(null,20,default));
            await using var count=source.CreateCommand("SELECT count(*) FROM audit_events WHERE action='conversation.read'");
            Assert.Equal(0L,await count.ExecuteScalarAsync());
        });
    }
    private static async Task InDatabase(Func<NpgsqlDataSource,Task> action)
    {
        var connection=Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!;
        await using var admin=NpgsqlDataSource.Create(connection);
        var schema="conversation_list_"+Guid.NewGuid().ToString("N");
        await using(var create=admin.CreateCommand($"CREATE SCHEMA {schema}")) await create.ExecuteNonQueryAsync();
        try { await using var source=NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(connection){SearchPath=schema}.ConnectionString); await new DatabaseMigrator(source).MigrateAsync(); await action(source); }
        finally {await using var drop=admin.CreateCommand($"DROP SCHEMA {schema} CASCADE");await drop.ExecuteNonQueryAsync();}
    }
}
