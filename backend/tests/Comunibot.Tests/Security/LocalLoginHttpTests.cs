using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Comunibot.Application.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Comunibot.Tests.Security;

public sealed class LocalLoginHttpTests
{
    [Fact]
    public async Task LoginIssuesAdministratorTokenAndDisablingRevokesAccess()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        using var denied = await client.PostAsJsonAsync("/api/auth/local/login", new { username = "tester", password = "wrong" });
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        using var login = await client.PostAsJsonAsync("/api/auth/local/login", new { username = "tester", password = "synthetic-password" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.True(login.Headers.CacheControl!.NoStore);
        var result = await login.Content.ReadFromJsonAsync<TokenResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", result!.Token);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/swagger/v1/swagger.json")).StatusCode);
        // Administrator-only endpoint, disabled transport proves authorization passed.
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.PostAsync($"/api/whatsapp/outbox/{Guid.NewGuid()}/dispatch", null)).StatusCode);
        factory.Accounts.Enabled = false;
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/swagger/v1/swagger.json")).StatusCode);
    }

    [Fact]
    public async Task LoginIsNotAvailableOutsideDevelopment()
    {
        using var factory = new Factory("Production");
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var response = await client.PostAsJsonAsync("/api/auth/local/login", new { username = "tester", password = "synthetic-password" });
        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, factory.Accounts.Attempts);
    }

    [Theory]
    [InlineData("Development", false)]
    [InlineData("Production", true)]
    public async Task LoginRateIsBounded(string environment, bool hosted)
    {
        using var factory = new Factory(environment, hosted);
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        for (var i = 0; i < 10; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/local/login", new { username = "tester", password = "wrong" })).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/auth/local/login", new { username = "tester", password = "wrong" })).StatusCode);
        Assert.Equal(10, factory.Accounts.Attempts);
    }

    [Fact]
    public async Task ProductionAccountsAuthenticateAndRevocationTakesEffect()
    {
        using var factory = new Factory("Production", hosted: true);
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/conversations?limit=0")).StatusCode);
        var login = await client.PostAsJsonAsync("/api/auth/local/login", new { username = "tester", password = "synthetic-password" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var result = await login.Content.ReadFromJsonAsync<TokenResponse>();
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(result!.Token);
        Assert.Equal("https://accounts.example.test", token.Issuer);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", result.Token);
        var protectedResponse = await client.GetAsync("/api/conversations?limit=0");
        Assert.Equal(HttpStatusCode.BadRequest, protectedResponse.StatusCode);
        Assert.True(protectedResponse.Headers.CacheControl!.NoStore);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/swagger/v1/swagger.json")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"/api/whatsapp/outbox/{Guid.NewGuid()}/dispatch", null)).StatusCode);
        factory.Accounts.Enabled = false;
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/conversations?limit=0")).StatusCode);
    }

    [Theory]
    [InlineData("Authentication:Accounts:SigningKey", "short")]
    [InlineData("Authentication:Accounts:Issuer", "http://insecure.test")]
    [InlineData("Authentication:Accounts:Audience", "")]
    [InlineData("Authentication:DevelopmentSigningKey", "development-key-must-not-be-used-in-production")]
    public void ProductionRejectsInvalidAuthenticationConfiguration(string key, string value)
    {
        using var factory = new Factory("Production", hosted: true, overrideKey: key, overrideValue: value);
        Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
    }
    private sealed record TokenResponse(string Token);
    private sealed class Accounts : ILocalAccounts
    {
        public bool Enabled = true;
        public int Attempts;
        public Task CreateAdministratorAsync(string username, string password, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> IsEnabledAsync(string subject, CancellationToken ct) => Task.FromResult(Enabled && subject == "synthetic-admin");
        public Task<LocalAccount?> AuthenticateAsync(string username, string password, CancellationToken ct)
        {
            Attempts++;
            return Task.FromResult<LocalAccount?>(Enabled && username == "tester" && password == "synthetic-password"
                ? new("synthetic-admin", "Administrator") : null);
        }
    }

    private sealed class Factory(string environment = "Development", bool hosted = false, string? overrideKey = null, string? overrideValue = null) : WebApplicationFactory<Program>
    {
        public Accounts Accounts { get; } = new();
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(environment);
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:DevelopmentSigningKey"] = environment == "Development" ? OperatorApiFactory.SigningKey : "",
                ["Authentication:Accounts:Enabled"] = hosted.ToString(),
                ["Authentication:Accounts:SigningKey"] = new string('p', 64),
                ["Authentication:Accounts:Issuer"] = "https://accounts.example.test",
                ["Authentication:Accounts:Audience"] = "comunibot-hosted",
                ["WhatsApp:SendingEnabled"] = "false"
                , ["ConnectionStrings:Comunibot"] = "Host=127.0.0.1;Database=unused_http_test;Username=unused"
            }));
            if (overrideKey is not null)
                builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?> { [overrideKey] = overrideValue }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<ILocalAccounts>();
                services.AddSingleton<ILocalAccounts>(Accounts);
            });
        }
    }
}
