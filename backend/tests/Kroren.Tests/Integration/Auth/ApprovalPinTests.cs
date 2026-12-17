using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Kroren.Api.Data;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Auth;

public sealed class ApprovalPinTests : IClassFixture<KrorenApiFactory>
{
    private readonly KrorenApiFactory _factory;

    public ApprovalPinTests(KrorenApiFactory factory)
    {
        _factory = factory;
    }

    private HttpClient CreateClientWithToken(string? token)
    {
        var client = _factory.CreateClient();
        if (!string.IsNullOrEmpty(token))
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        return client;
    }

    [Fact(DisplayName = "B5.4 · Giriş yapmadan onay PIN'i belirlenemez (401)")]
    [Trait("Kural", "B5-M4"), Trait("Tur", "Entegrasyon")]
    public async Task SetApprovalPin_WithoutAuth_Returns401()
    {
        // Verilen
        var client = CreateClientWithToken(null);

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
        var token = await _factory.LoginAsync(username); // Mevcut helper metoduna göre uyarla
        var client = CreateClientWithToken(token);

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
        var token = await _factory.LoginAsync("yonetici");
        var client = CreateClientWithToken(token);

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
        var token = await _factory.LoginAsync("yonetici");
        var client = CreateClientWithToken(token);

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