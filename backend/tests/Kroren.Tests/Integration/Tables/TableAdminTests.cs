using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Tables;

/// <summary>POST/PUT /api/tables, POST/GET /api/tables/{id}/qr (CONTRACT Bölüm 1, 1.3, 4 madde 17–19, 5.4).</summary>
public class TableAdminTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private static int _lastNo = 200;

    private static int NextNo() => Interlocked.Increment(ref _lastNo);

    private async Task<HttpClient> StaffAsync(StaffRole role)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var staff = new Staff { Username = $"{role.ToString().ToLowerInvariant()}.{Guid.NewGuid():N}"[..24], FullName = $"Deneme {role}", Role = role, PasswordHash = "test-ozet" };
        db.Staff.Add(staff);
        await db.SaveChangesAsync();

        var client = factory.CreateClient();
        var token = factory.Services.GetRequiredService<TokenService>().CreateStaffToken(staff.Id, staff.Username, role).Token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private async Task<int> CreateAsync(HttpClient manager, int no)
    {
        var response = await manager.PostAsJsonAsync("/api/tables", new { no });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadAsync(response)).GetProperty("id").GetInt32();
    }

    private async Task<string> QrKeyAsync(int tableId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await db.DiningTables.SingleAsync(t => t.Id == tableId)).QrKey;
    }

    /// <summary>Müşteri QR'ı okutur: masa oturumu token'ı (ya da 404 durum kodu).</summary>
    private async Task<(HttpStatusCode Status, string? Token)> OpenSessionAsync(string qrKey)
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/public/sessions", new { qrKey });
        return response.StatusCode == HttpStatusCode.OK
            ? (response.StatusCode, (await ReadAsync(response)).GetProperty("tableSessionToken").GetString())
            : (response.StatusCode, null);
    }

    private async Task<HttpStatusCode> MenuStatusAsync(string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (await client.GetAsync("/api/public/menu")).StatusCode;
    }

    [Fact(DisplayName = "B5.4 · Yönetici masa ekler (201): masa boş ve aktif; QR anahtarı en az 22 karakter; QR adresi /masa/{anahtar}")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task Create_Table()
    {
        // Verilen
        var manager = await StaffAsync(StaffRole.Manager);
        var no = NextNo();

        // Ne zaman
        var response = await manager.PostAsJsonAsync("/api/tables", new { no });

        // O zaman
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var table = await ReadAsync(response);
        Assert.Equal(no, table.GetProperty("no").GetInt32());
        Assert.Equal("Empty", table.GetProperty("status").GetString());
        var id = table.GetProperty("id").GetInt32();
        var key = await QrKeyAsync(id);
        Assert.True(key.Length >= 22);

        var qr = await ReadAsync(await manager.GetAsync($"/api/tables/{id}/qr"));
        Assert.Equal(no, qr.GetProperty("tableNo").GetInt32());
        Assert.EndsWith($"/masa/{key}", qr.GetProperty("qrUrl").GetString());
    }

    [Theory(DisplayName = "B1.3 · Masa numarası 1–999 (1 ve 999 kabul, 0 ve 1000 ret)")]
    [InlineData(1, HttpStatusCode.Created)]
    [InlineData(999, HttpStatusCode.Created)]
    [InlineData(0, HttpStatusCode.BadRequest)]
    [InlineData(1000, HttpStatusCode.BadRequest)]
    [Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    public async Task TableNo_Limits(int no, HttpStatusCode expected)
    {
        var manager = await StaffAsync(StaffRole.Manager);

        var response = await manager.PostAsJsonAsync("/api/tables", new { no });

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact(DisplayName = "B1.3 · Aynı numaralı ikinci masa eklenemez ve numara başka masaya verilemez (409 DUPLICATE_VALUE)")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    public async Task DuplicateNo_Returns409()
    {
        // Verilen
        var manager = await StaffAsync(StaffRole.Manager);
        var first = NextNo();
        await CreateAsync(manager, first);
        var secondId = await CreateAsync(manager, NextNo());

        // Ne zaman
        var create = await manager.PostAsJsonAsync("/api/tables", new { no = first });
        var update = await manager.PutAsJsonAsync($"/api/tables/{secondId}", new { no = first });

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, create.StatusCode);
        Assert.Equal(ErrorCodes.DuplicateValue, (await ReadAsync(create)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.Conflict, update.StatusCode);
        Assert.Equal(ErrorCodes.DuplicateValue, (await ReadAsync(update)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "B5.4 · Masa numarası düzeltilir (200)")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task Update_No()
    {
        var manager = await StaffAsync(StaffRole.Manager);
        var id = await CreateAsync(manager, NextNo());
        var newNo = NextNo();

        var response = await manager.PutAsJsonAsync($"/api/tables/{id}", new { no = newNo });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(newNo, (await ReadAsync(response)).GetProperty("no").GetInt32());
    }

    [Fact(DisplayName = "B4-M18 · Açık adisyonu olan masa pasifleştirilemez (409 TABLE_HAS_OPEN_BILL)")]
    [Trait("Kural", "B4-M18"), Trait("Tur", "Entegrasyon")]
    public async Task Deactivate_WithOpenBill_Returns409()
    {
        // Verilen: masada açık adisyon var
        var manager = await StaffAsync(StaffRole.Manager);
        var id = await CreateAsync(manager, NextNo());
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Bills.Add(new Bill { TableId = id, OpenedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }

        // Ne zaman
        var response = await manager.PutAsJsonAsync($"/api/tables/{id}", new { isActive = false });

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.TableHasOpenBill, (await ReadAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "B4-M19 · Masa pasifleşince açık oturumlar biter (TableDeactivated) ve QR ile yeni oturum açılmaz")]
    [Trait("Kural", "B4-M19"), Trait("Tur", "Entegrasyon")]
    public async Task Deactivate_RevokesSessions()
    {
        // Verilen: müşteri QR'ı okutup oturum açtı
        var manager = await StaffAsync(StaffRole.Manager);
        var id = await CreateAsync(manager, NextNo());
        var key = await QrKeyAsync(id);
        var (_, token) = await OpenSessionAsync(key);
        Assert.Equal(HttpStatusCode.OK, await MenuStatusAsync(token!));

        // Ne zaman
        var response = await manager.PutAsJsonAsync($"/api/tables/{id}", new { isActive = false });

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await MenuStatusAsync(token!));
        Assert.Equal(HttpStatusCode.NotFound, (await OpenSessionAsync(key)).Status);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(SessionEndReason.TableDeactivated, (await db.TableSessions.SingleAsync(s => s.TableId == id)).RevokeReason);
    }

    [Fact(DisplayName = "B4-M17 · QR yenilenince eski anahtar ve oturumları geçersiz olur (QrRenewed); yeni anahtarla oturum açılır")]
    [Trait("Kural", "B4-M17"), Trait("Tur", "Entegrasyon")]
    public async Task RenewQr_InvalidatesOldKeyAndSessions()
    {
        // Verilen
        var manager = await StaffAsync(StaffRole.Manager);
        var id = await CreateAsync(manager, NextNo());
        var oldKey = await QrKeyAsync(id);
        var (_, oldToken) = await OpenSessionAsync(oldKey);

        // Ne zaman
        var response = await manager.PostAsync($"/api/tables/{id}/qr", null);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var newKey = await QrKeyAsync(id);
        Assert.NotEqual(oldKey, newKey);
        Assert.EndsWith($"/masa/{newKey}", (await ReadAsync(response)).GetProperty("qrUrl").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, await MenuStatusAsync(oldToken!));
        Assert.Equal(HttpStatusCode.NotFound, (await OpenSessionAsync(oldKey)).Status);
        Assert.Equal(HttpStatusCode.OK, (await OpenSessionAsync(newKey)).Status);
    }

    [Fact(DisplayName = "B5.4 · Olmayan masa düzeltilemez, QR'ı yenilenemez ve görülemez (404)")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task MissingTable_Returns404()
    {
        var manager = await StaffAsync(StaffRole.Manager);

        Assert.Equal(HttpStatusCode.NotFound, (await manager.PutAsJsonAsync("/api/tables/999999", new { no = NextNo() })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await manager.PostAsync("/api/tables/999999/qr", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync("/api/tables/999999/qr")).StatusCode);
    }

    [Fact(DisplayName = "B5.4 · Kasiyer masa ekleyemez ve QR göremez (403); oturumsuz istek 401")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task NonManager_Forbidden()
    {
        var cashier = await StaffAsync(StaffRole.Cashier);

        var create = await cashier.PostAsJsonAsync("/api/tables", new { no = NextNo() });
        var qr = await cashier.GetAsync("/api/tables/1/qr");
        var anonymous = await factory.CreateClient().PostAsJsonAsync("/api/tables", new { no = NextNo() });

        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, qr.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }
}
