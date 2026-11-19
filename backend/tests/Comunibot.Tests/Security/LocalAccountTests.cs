using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Tests.Security;

public sealed class LocalAccountTests
{
    [PostgresFact]
    public async Task PersistentAdministratorChecksPasswordLocksAndCanBeDisabled()
    {
        var connection = Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!;
        await using var admin = NpgsqlDataSource.Create(connection);
        var schema = "local_accounts_" + Guid.NewGuid().ToString("N");
        await Execute(admin, $"CREATE SCHEMA {schema}");
        try
        {
            var isolated = new NpgsqlConnectionStringBuilder(connection) { SearchPath = schema }.ConnectionString;
            await using var source = NpgsqlDataSource.Create(isolated);
            await new DatabaseMigrator(source).MigrateAsync();
            await new DatabaseMigrator(source).MigrateAsync();
            var store = new PostgresLocalAccounts(source);
            const string password = "synthetic-local-test-password";
            await store.CreateAdministratorAsync("tester", password, default);
            await Assert.ThrowsAsync<PostgresException>(() => store.CreateAdministratorAsync("tester", "other-password", default));
            Assert.Null(await store.AuthenticateAsync("missing", password, default));
            Assert.Null(await store.AuthenticateAsync("tester", "wrong-password", default));
            await using var reopened = NpgsqlDataSource.Create(isolated);
            var persisted = new PostgresLocalAccounts(reopened);
            var account = await persisted.AuthenticateAsync(" TESTER ", password, default);
            Assert.NotNull(account);
            Assert.Equal("Administrator", account.Role);
            Assert.True(await persisted.IsEnabledAsync(account.Subject, default));
            for (var i = 0; i < 5; i++) Assert.Null(await persisted.AuthenticateAsync("tester", "wrong-password", default));
            Assert.Null(await persisted.AuthenticateAsync("tester", password, default));
            await Execute(source, "UPDATE local_accounts SET locked_until = clock_timestamp() - interval '1 second'");
            Assert.NotNull(await persisted.AuthenticateAsync("tester", password, default));
            await Execute(source, "UPDATE local_accounts SET enabled = false");
            Assert.Null(await persisted.AuthenticateAsync("tester", password, default));
            Assert.False(await persisted.IsEnabledAsync(account.Subject, default));
            await using var query = source.CreateCommand("SELECT octet_length(password_hash), octet_length(salt) FROM local_accounts");
            await using var reader = await query.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal(32, reader.GetInt32(0));
            Assert.Equal(32, reader.GetInt32(1));
        }
        finally { await Execute(admin, $"DROP SCHEMA {schema} CASCADE"); }
    }

    private static async Task Execute(NpgsqlDataSource source, string sql)
    {
        await using var command = source.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }
}
