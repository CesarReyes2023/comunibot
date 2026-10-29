using Comunibot.Api.Configuration;
using Comunibot.Api.WhatsApp;
using Comunibot.Application.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Comunibot.Tests.WhatsApp;

public class WhatsAppInboxWorkerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WorkerOnlyRunsWhenExplicitlyEnabled(bool enabled)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["WhatsApp:ProcessingEnabled"] = enabled.ToString()
        }).Build();
        var store = new ObservedStore();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddComunibot(configuration);
        services.AddSingleton<IWhatsAppProcessingStore>(store);
        await using var provider = services.BuildServiceProvider();
        var workers = provider.GetServices<IHostedService>().OfType<WhatsAppInboxWorker>().ToArray();
        if (!enabled)
        {
            Assert.Empty(workers);
            Assert.False(store.Called.Task.IsCompleted);
            return;
        }
        var worker = Assert.Single(workers);
        await worker.StartAsync(default);
        try { await store.Called.Task.WaitAsync(TimeSpan.FromSeconds(5)); }
        finally { await worker.StopAsync(default); }
    }

    private sealed class ObservedStore : IWhatsAppProcessingStore
    {
        public TaskCompletionSource Called { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<bool> ProcessNextAsync(Func<string, WhatsAppMessageDecision> prepare, CancellationToken cancellationToken)
        {
            Assert.Equal("basura", prepare(" basura ").Content);
            Called.TrySetResult();
            return Task.FromResult(false);
        }
    }
}
