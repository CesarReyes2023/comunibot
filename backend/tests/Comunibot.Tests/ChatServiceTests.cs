using Comunibot.Application.Conversations;

namespace Comunibot.Tests;

public class ChatServiceTests
{
    [Fact]
    public void GenerateResponse_ShouldRecognizeRecyclingInSpanish()
    {
        var result = new ChatService().GenerateResponse("No recogieron el reciclaje");
        Assert.Contains("Puedo ayudarte", result);
    }

    [Fact]
    public void GenerateResponse_ShouldRequestMinimalDetailsAndDiscloseLimitationsForMissedCollection()
    {
        var service = new ChatService();

        var result = service.GenerateResponse("No recogieron la basura");

        Assert.Contains("intersección aproximada", result, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("No compartas una dirección completa", result, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("no envía reportes a NYC 311", result, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("no confirma plazos", result, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GenerateResponse_ShouldNotClaimSupportForOtherIssues()
    {
        var service = new ChatService();

        var result = service.GenerateResponse("Hay un bache en mi calle");

        Assert.Contains("solo cubre", result, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("He recibido tu mensaje", result, StringComparison.OrdinalIgnoreCase);
    }
}
