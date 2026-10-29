using Comunibot.Application.Messaging;

namespace Comunibot.Api.WhatsApp;

public sealed class WhatsAppInboxWorker(IServiceScopeFactory scopes, ILogger<WhatsAppInboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = TimeSpan.FromSeconds(2);
            try
            {
                using var scope = scopes.CreateScope();
                if (await scope.ServiceProvider.GetRequiredService<ProcessWhatsAppInbox>().ExecuteAsync(stoppingToken))
                    delay = TimeSpan.FromMilliseconds(50);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception)
            {
                // Database exceptions may contain citizen data. Never log their text or parameters.
                logger.LogWarning("WhatsApp inbox processing failed; pending work will be retried in 10 seconds.");
                delay = TimeSpan.FromSeconds(10);
            }
            try { await Task.Delay(delay, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
