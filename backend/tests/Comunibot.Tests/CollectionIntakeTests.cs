using Comunibot.Application.Conversations;
using Comunibot.Domain.Conversations;
using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Tests;

public sealed class CollectionIntakeTests
{
    private static readonly DateOnly Today = new(2026, 11, 7);

    [Theory]
    [InlineData("No recogieron la basura", "basura")]
    [InlineData("missed recycling", "reciclaje")]
    public void RecognizesMaterialAndRequiresExplicitDistrict(string message, string material)
    {
        var turn = CollectionIntakeFlow.Advance(new(), message, Today);
        Assert.Equal(material, turn.State.Material);
        Assert.Equal("borough", turn.State.Step);
        Assert.Contains("asistente automatizado", turn.Response);
        Assert.Equal("borough", turn.State.Advance("Brooklyn", Today).Step);
        Assert.Equal("neighborhood", turn.State.Advance("Queens", Today).Step);
    }

    [Theory]
    [InlineData("basura y reciclaje")]
    [InlineData("Hay un bache")]
    [InlineData("basurales")]
    public void AmbiguousAndUnsupportedInputDoesNotInventMaterial(string message)
        => Assert.Equal("issue", new CollectionIntake().Advance(message, Today).Step);

    [Fact]
    public void RequiresValidFieldsAndConfirmationBeforeDraft()
    {
        var state = new CollectionIntake().Advance("basura", Today).Advance("Queens", Today);
        Assert.Equal(state, state.Advance(new string('x', 121), Today));
        state = state.Advance("Astoria", Today).Advance("31st Ave y 35th St", Today);
        Assert.Equal("date", state.Advance("2026-02-30", Today).Step);
        Assert.Equal("date", state.Advance("2026-11-08", Today).Step);
        state = state.Advance("2026-11-06", Today);
        Assert.Equal("review", state.Step);
        Assert.Equal("review", state.Advance("enviar", Today).Step);
        var draft = CollectionIntakeFlow.Advance(state, "confirmar", Today);
        Assert.Equal("ready", draft.State.Step);
        Assert.Contains("BORRADOR PARA REVISIÓN", draft.Response);
        Assert.Contains("No enviado", draft.Response);
        Assert.Contains("pendiente de validación", draft.Response);
        Assert.Equal(new CollectionIntake(), draft.State.Advance("reiniciar", Today));
    }

    [Theory]
    [InlineData("enviar")]
    [InlineData(" ENVIAR SOLICITUD ")]
    [InlineData("autorizo")]
    [InlineData("autorizo el envío")]
    [InlineData("autorizo el envio")]
    [InlineData("aprobar")]
    public void SubmissionCommandsNeverBecomeLocationsOrApproval(string input)
    {
        foreach (var step in new[] { "issue", "borough", "neighborhood", "intersection", "date", "review", "ready" })
        {
            var state = new CollectionIntake(Step: step, Material: "basura");
            Assert.Equal(state, state.Advance(input, Today));
            var turn = CollectionIntakeFlow.Advance(state, input, Today);
            Assert.Equal(state, turn.State);
            Assert.Contains("No se ha registrado una autorización", turn.Response);
            Assert.DoesNotContain("BORRADOR PARA REVISIÓN", turn.Response);
            Assert.Null(turn.EvidenceId);
        }
    }

    [PostgresFact]
    public async Task ConversationResumesAcrossConnectionsAndStateRollsBackWithMessages()
    {
        var connection = Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!;
        await using var admin = NpgsqlDataSource.Create(connection);
        var schema = "intake_" + Guid.NewGuid().ToString("N");
        await Execute(admin, $"CREATE SCHEMA {schema}");
        try
        {
            var isolated = new NpgsqlConnectionStringBuilder(connection) { SearchPath = schema }.ConnectionString;
            await using var source = NpgsqlDataSource.Create(isolated);
            await new DatabaseMigrator(source).MigrateAsync();
            var actor = new TestOperator(IsAdministrator: true);
            var store = new PostgresConversationStore(source, actor);
            var service = new ConversationService(store);
            var first = (await service.SendAsync("No recogieron la basura", null, default))!;
            var id = first.ConversationId;
            Assert.Contains("Queens", first.Response);
            await using var reopened = NpgsqlDataSource.Create(isolated);
            service = new ConversationService(new PostgresConversationStore(reopened, actor));
            Assert.Contains("barrio", (await service.SendAsync("Queens", id, default))!.Response);
            await Assert.ThrowsAsync<PostgresException>(() => store.AppendGuidedExchangeAsync(id, false, "dato",
                (state, _) => new(state with { Step = "ready" }, new string('x', 4001)), default));
            Assert.Equal(4, (await store.GetAsync(id, default))!.Messages.Count);
            Assert.Contains("intersección", (await service.SendAsync("Astoria", id, default))!.Response);
            await service.SendAsync("31st Ave y 35th St", id, default);
            await service.SendAsync("2026-01-15", id, default);
            Assert.Contains("BORRADOR", (await service.SendAsync("confirmar", id, default))!.Response);
            var stranger = new ConversationService(new PostgresConversationStore(source, new TestOperator("stranger")));
            Assert.Null(await stranger.SendAsync("reiniciar", id, default));
            Assert.Equal(12, (await store.GetAsync(id, default))!.Messages.Count);
        }
        finally { await Execute(admin, $"DROP SCHEMA {schema} CASCADE"); }
    }

    private static async Task Execute(NpgsqlDataSource source, string sql)
    {
        await using var command = source.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }
}
