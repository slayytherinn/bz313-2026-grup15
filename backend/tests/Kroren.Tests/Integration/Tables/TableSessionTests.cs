using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Kroren.Tests.Integration.Orders.OrderApiTestData;

namespace Kroren.Tests.Integration.Tables;

/// <summary>POST /api/public/sessions (CONTRACT Bölüm 1.4, Bölüm 4 madde 15, Bölüm 5.1).</summary>
public class TableSessionTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private static int _lastTableNo = 1400;

    private async Task<DiningTable> TableAsync(bool active = true)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var table = new DiningTable { No = Interlocked.Increment(ref _lastTableNo), QrKey = Guid.NewGuid().ToString("N"), IsActive = active };
        db.DiningTables.Add(table);
        await db.SaveChangesAsync();
        return table;
    }

    private Task<HttpResponseMessage> OpenAsync(string? qrKey) =>
        factory.CreateClient().PostAsJsonAsync("/api/public/sessions", new { qrKey });

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    [Fact(DisplayName = "H1 AC1 · Geçerli QR ile masa oturumu açılır: 200, token, masa numarası ve 3 saatlik süre")]
    [Trait("Hikaye", "H1"), Trait("AC", "AC1"), Trait("Kural", "B4-M15"), Trait("Tur", "Entegrasyon")]
    public async Task ValidQr_OpensSession()
    {
        // Verilen
        var table = await TableAsync();
        var before = DateTimeOffset.UtcNow;

        // Ne zaman
        var response = await OpenAsync(table.QrKey);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadAsync(response);
        Assert.False(string.IsNullOrEmpty(body.GetProperty("tableSessionToken").GetString()));
        Assert.Equal(table.Id, body.GetProperty("tableId").GetInt32());
        Assert.Equal(table.No, body.GetProperty("tableNo").GetInt32());
        var expiresAt = body.GetProperty("expiresAt").GetDateTimeOffset();
        Assert.InRange(expiresAt, before.AddHours(3).AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(3).AddMinutes(1));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var session = await db.TableSessions.SingleAsync(s => s.TableId == table.Id);
        Assert.Null(session.RevokedAt);
        Assert.Equal(expiresAt, session.ExpiresAt, TimeSpan.FromSeconds(1));
    }

    [Fact(DisplayName = "H2 AC1 · Oturumdan alınan token'la sipariş gönderilir")]
    [Trait("Hikaye", "H2"), Trait("AC", "AC1"), Trait("Tur", "Entegrasyon")]
    public async Task SessionToken_CanSubmitOrder()
    {
        // Verilen: menüde ürünler var; müşteri başka bir masanın QR'ını okuttu
        var menu = await ArrangeAsync(factory);
        var table = await TableAsync();
        var token = (await ReadAsync(await OpenAsync(table.QrKey))).GetProperty("tableSessionToken").GetString()!;
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Ne zaman
        var response = await SubmitAsync(client, SampleOrder(menu));

        // O zaman: sipariş bu masaya yazılır
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(table.No, (await ReadJsonAsync(response)).GetProperty("tableNo").GetInt32());
    }

    [Fact(DisplayName = "H1 AC2 · Geçersiz QR ile oturum açılmaz (404 TABLE_NOT_FOUND)")]
    [Trait("Hikaye", "H1"), Trait("AC", "AC2"), Trait("Tur", "Entegrasyon")]
    public async Task UnknownQr_Returns404()
    {
        var response = await OpenAsync("bu-anahtar-hicbir-masada-yok-123");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ErrorCodes.TableNotFound, (await ReadAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "B4-M18 · Pasif masanın QR'ı ile oturum açılmaz (404 TABLE_NOT_FOUND)")]
    [Trait("Kural", "B4-M18"), Trait("Tur", "Entegrasyon")]
    public async Task InactiveTable_Returns404()
    {
        // Verilen
        var table = await TableAsync(active: false);

        // Ne zaman
        var response = await OpenAsync(table.QrKey);

        // O zaman: oturum da oluşmaz
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ErrorCodes.TableNotFound, (await ReadAsync(response)).GetProperty("code").GetString());
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.TableSessions.AnyAsync(s => s.TableId == table.Id));
    }

    [Theory(DisplayName = "B1.3 · QR anahtarı boşsa oturum açılmaz (400 VALIDATION_FAILED)")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    public async Task EmptyQr_Returns400(string? qrKey)
    {
        var response = await OpenAsync(qrKey);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, (await ReadAsync(response)).GetProperty("code").GetString());
    }
}
