using System.Net;
using Kroren.Api.Features.Auth;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Seed;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kroren.Tests.Integration.Auth;

public sealed class ApprovalPinTests : IClassFixture<KrorenApiFactory>
{
    private static readonly HostingEnvironment Development = new() { EnvironmentName = Environments.Development };

    private readonly KrorenApiFactory _factory;

    public ApprovalPinTests(KrorenApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> CreateClientForUserAsync(string username, string password = DevelopmentSeedData.DemoPassword)
    {
        // Deneme verisi (yonetici, kasa1, garson1, yazici) test ortamında kendiliğinden yüklenmez; zaten yüklüyse bir şey yapmaz.
        await DevelopmentSeedExtensions.SeedIfDevelopmentAsync(_factory.Services, Development, NullLogger.Instance);

        var client = _factory.CreateClient();
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(username, password));
        loginResponse.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await loginResponse.Content.ReadAsStringAsync());
        var token = doc.RootElement.GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact(DisplayName = "B5.4 · Giriş yapmadan onay PIN'i belirlenemez (401)")]
    [Trait("Kural", "B5-M4"), Trait("Tur", "Entegrasyon")]
    public async Task SetApprovalPin_WithoutAuth_Returns401()
    {
        // Verilen
        var client = _factory.CreateClient();

        // Ne zaman
        var response = await client.PutAsJsonAsync("/api/staff/me/approval-pin", new { pin = "4821" });

        // O zaman
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory(DisplayName = "B5.4 · Manager dışındaki roller onay PIN'i belirleyemez (403)")]
    [Trait("Kural", "B5-M4"), Trait("Tur", "Entegrasyon")]
    [InlineData("kasa1")]
    [InlineData("garson1")]
    [InlineData("yazici")]
    public async Task SetApprovalPin_NonManagerRole_Returns403(string username)
    {
        // Verilen
        var client = await CreateClientForUserAsync(username);

        // Ne zaman
        var response = await client.PutAsJsonAsync("/api/staff/me/approval-pin", new { pin = "4821" });

        // O zaman
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory(DisplayName = "B1.3 · 4 rakam olmayan onay PIN'i 400 VALIDATION_FAILED döner")]
    [Trait("Kural", "B1-M3"), Trait("Tur", "Entegrasyon")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123")]
    [InlineData("12345")]
    [InlineData("12a4")]
    public async Task SetApprovalPin_InvalidPin_Returns400(string? invalidPin)
    {
        // Verilen
        var client = await CreateClientForUserAsync("yonetici");

        // Ne zaman
        var response = await client.PutAsJsonAsync("/api/staff/me/approval-pin", new { pin = invalidPin });

        // O zaman
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact(DisplayName = "B5.4 · Manager geçerli 4 haneli PIN belirler ve özet olarak saklanır (204)")]
    [Trait("Kural", "B5-M4"), Trait("Tur", "Entegrasyon")]
    public async Task SetApprovalPin_ValidPin_Returns204AndStoresHash()
    {
        // Verilen
        const string newPin = "4821";
        var client = await CreateClientForUserAsync("yonetici");

        // Ne zaman
        var response = await client.PutAsJsonAsync("/api/staff/me/approval-pin", new { pin = newPin });

        // O zaman
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var manager = await db.Staff.SingleAsync(s => s.Username == "yonetici");

        Assert.False(string.IsNullOrWhiteSpace(manager.ApprovalPinHash));
        Assert.NotEqual(newPin, manager.ApprovalPinHash);
    }
}
