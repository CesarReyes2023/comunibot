using Comunibot.Application.Security;
using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Tests.Security;

public class OperatorDirectoryTests
{
    [Theory]
    [InlineData(null, "issuer", false)]
    [InlineData("subject", " ", false)]
    [InlineData("subject", "issuer", true)]
    public void IdentityMustBeComplete(string? subject, string? issuer, bool expected)
        => Assert.Equal(expected, ManageOperators.IsValidIdentity(subject, issuer));

    [PostgresFact]
    public async Task DirectoryDisablesAccessWithoutDeletingHistoryAndAuditsAtomically()
    {
        var connectionString = Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!;
        await using var root = NpgsqlDataSource.Create(connectionString);
        var schema = "operators_" + Guid.NewGuid().ToString("N");
        await using (var create = root.CreateCommand($"CREATE SCHEMA {schema}")) await create.ExecuteNonQueryAsync();
        try
        {
            var settings = new NpgsqlConnectionStringBuilder(connectionString) { SearchPath = schema };
            await using var source = NpgsqlDataSource.Create(settings.ConnectionString);
            await new DatabaseMigrator(source).MigrateAsync();
            await new DatabaseMigrator(source).MigrateAsync();
            var admin = new TestOperator("admin", "issuer", true);
            var alice = new TestOperator("alice", "issuer");
            var directory = new PostgresOperatorDirectory(source, admin);
            var conversations = new PostgresConversationStore(source, alice);
            var id = Guid.NewGuid();
            Assert.Null(await directory.FindAsync(alice.Subject, alice.Issuer, default));
            Assert.False(await conversations.AppendExchangeAsync(id, true, "basura", "respuesta", default));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new PostgresOperatorDirectory(source, alice).SetAsync("alice", "issuer", true, default));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new ManageOperators(directory, alice).SetAsync("alice", "issuer", true, default));
            await directory.SetAsync(alice.Subject, alice.Issuer, true, default);
            Assert.True(await conversations.AppendExchangeAsync(id, true, "basura", "respuesta", default));
            Assert.NotNull(await conversations.GetAsync(id, default));
            var wrongIssuer = new PostgresConversationStore(source, alice with { Issuer = "other" });
            Assert.False(await wrongIssuer.AppendExchangeAsync(Guid.NewGuid(), true, "basura", "respuesta", default));
            Assert.Null(await wrongIssuer.GetAsync(id, default));

            var brokenAudit = new PostgresOperatorDirectory(source, admin with { Subject = new string('x', 257) });
            await Assert.ThrowsAsync<PostgresException>(() => brokenAudit.SetAsync("alice", "issuer", false, default));
            Assert.True((await directory.FindAsync("alice", "issuer", default))!.Enabled);
            await Assert.ThrowsAsync<PostgresException>(() => brokenAudit.SetAsync("new-user", "issuer", true, default));
            Assert.Null(await directory.FindAsync("new-user", "issuer", default));
            await Assert.ThrowsAsync<PostgresException>(() => brokenAudit.FindAsync("alice", "issuer", default));

            await directory.SetAsync("alice", "issuer", false, default);
            Assert.False((await directory.FindAsync("alice", "issuer", default))!.Enabled);
            Assert.Null(await conversations.GetAsync(id, default));
            Assert.False(await conversations.AppendExchangeAsync(id, false, "basura", "respuesta", default));
            Assert.False(await conversations.AppendExchangeAsync(Guid.NewGuid(), true, "basura", "respuesta", default));
            var assignments = new PostgresConversationAssignments(source, admin);
            await Assert.ThrowsAsync<OperatorNotEnabledException>(() => assignments.SetAsync(id, "alice", "issuer", default));
            await Assert.ThrowsAsync<OperatorNotEnabledException>(() => assignments.SetAsync(id, "unknown", "issuer", default));
            Assert.Equal(2, (await new PostgresConversationStore(source, admin).GetAsync(id, default))!.Messages.Count);
            await directory.SetAsync("alice", "issuer", true, default);
            Assert.NotNull(await conversations.GetAsync(id, default));
            Assert.True(await assignments.SetAsync(id, null, null, default));
            Assert.Null(await conversations.GetAsync(id, default));
            Assert.True(await assignments.SetAsync(id, "alice", "issuer", default));
            await using var reopened = NpgsqlDataSource.Create(settings.ConnectionString);
            Assert.True((await new PostgresOperatorDirectory(reopened, admin).FindAsync("alice", "issuer", default))!.Enabled);
            await using var events = source.CreateCommand("SELECT count(*) FROM operator_events WHERE action IN ('enabled', 'disabled')");
            Assert.Equal(3L, await events.ExecuteScalarAsync());
        }
        finally
        {
            await using var cleanup = root.CreateCommand($"DROP SCHEMA {schema} CASCADE");
            await cleanup.ExecuteNonQueryAsync();
        }
    }
}
