using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Auth;

public sealed class StaffAdminTests : IClassFixture<KrorenApiFactory>
{
    private const string TestPassword = "Test1234!";

    private readonly KrorenApiFactory _factory;
    private readonly HttpClient _client;

    public StaffAdminTests(KrorenApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    // Her test kendi personelini oluşturur; geliştirme seed'indeki hesaplara bağlı değildir.
    private async Task<string> CreateStaffInDbAsync(StaffRole role, string prefix)
    {
        var username = $"{prefix}_{Guid.NewGuid():N}"[..15];
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Staff>>();

        var staff = new Staff
        {
            Username = username,
            FullName = "Deneme " + username,
            Role = role,
            PasswordHash = string.Empty,
            IsActive = true
        };
        staff.PasswordHash = hasher.HashPassword(staff, TestPassword);
        db.Staff.Add(staff);
        await db.SaveChangesAsync();

        return username;
    }

    // Yanıtı DTO'ya çevirmeden JsonDocument ile okuruz; role alanı metin olarak gelir.
    private async Task<string> LoginAsAsync(string username, string password)
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login", new { username, password });
        response.EnsureSuccessStatusCode();
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        return json.GetProperty("accessToken").GetString()!;
    }

    private void UseToken(string token) =>
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    private async Task LoginAsNewStaffAsync(StaffRole role, string prefix)
    {
        var username = await CreateStaffInDbAsync(role, prefix);
        var token = await LoginAsAsync(username, TestPassword);
        UseToken(token);
    }

    [Fact(DisplayName = "Personel · Giriş yoksa GET /api/staff 401 döner")]
    [Trait("Kural", "B5-4"), Trait("Tur", "Entegrasyon")]
    public async Task List_WithoutToken_Returns401()
    {
        // Verilen
        _client.DefaultRequestHeaders.Authorization = null;

        // Ne zaman
        var response = await _client.GetAsync("/api/staff");

        // O zaman
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "Personel · Cashier GET /api/staff isterse 403 döner")]
    [Trait("Kural", "B5-4"), Trait("Tur", "Entegrasyon")]
    public async Task List_AsCashier_Returns403()
    {
        // Verilen
        await LoginAsNewStaffAsync(StaffRole.Cashier, "kasa");

        // Ne zaman
        var response = await _client.GetAsync("/api/staff");

        // O zaman
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact(DisplayName = "Personel · Manager personel ekler, yanıt hash içermez (201)")]
    [Trait("Kural", "B5-4"), Trait("Tur", "Entegrasyon")]
    public async Task Create_AsManager_Returns201_WithoutHashes()
    {
        // Verilen
        await LoginAsNewStaffAsync(StaffRole.Manager, "yon");
        var username = $"garson_{Guid.NewGuid():N}"[..16];

        // Ne zaman
        var response = await _client.PostAsJsonAsync("/api/staff", new
        {
            username,
            fullName = "Yeni Garson",
            role = "Waiter",
            password = "Password123!"
        });

        // O zaman
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("approvalPinHash", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact(DisplayName = "Personel · Aynı kullanıcı adı 409 DUPLICATE_VALUE döner")]
    [Trait("Kural", "B1-3"), Trait("Tur", "Entegrasyon")]
    public async Task Create_DuplicateUsername_Returns409()
    {
        // Verilen
        var existingUsername = await CreateStaffInDbAsync(StaffRole.Cashier, "kasa");
        await LoginAsNewStaffAsync(StaffRole.Manager, "yon");

        // Ne zaman
        var response = await _client.PostAsJsonAsync("/api/staff", new
        {
            username = existingUsername,
            fullName = "Kopya Kasa",
            role = "Cashier",
            password = "Password123!"
        });

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var doc = await response.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.Equal(ErrorCodes.DuplicateValue, doc!.RootElement.GetProperty("code").GetString());
    }

    [Fact(DisplayName = "Personel · Pasif yapılan personel giriş yapamaz")]
    [Trait("Kural", "B3-Staff"), Trait("Tur", "Entegrasyon")]
    public async Task DeactivatedStaff_CannotLogin()
    {
        // Verilen
        await LoginAsNewStaffAsync(StaffRole.Manager, "yon");
        var username = $"pasif_{Guid.NewGuid():N}"[..15];

        var createResp = await _client.PostAsJsonAsync("/api/staff", new
        {
            username,
            fullName = "Pasif Test",
            role = "Waiter",
            password = "Password123!"
        });
        createResp.EnsureSuccessStatusCode();
        var createdJson = JsonDocument.Parse(await createResp.Content.ReadAsStringAsync()).RootElement;
        var createdId = createdJson.GetProperty("id").GetInt32();

        // Ne zaman
        var patchResp = await _client.PatchAsJsonAsync($"/api/staff/{createdId}", new { isActive = false });
        patchResp.EnsureSuccessStatusCode();

        _client.DefaultRequestHeaders.Authorization = null;
        var loginResp = await _client.PostAsJsonAsync("/api/auth/login", new { username, password = "Password123!" });

        // O zaman
        Assert.Equal(HttpStatusCode.Unauthorized, loginResp.StatusCode);
    }

    [Fact(DisplayName = "Personel · Manager rolü değişince ApprovalPinHash temizlenir")]
    [Trait("Kural", "B3-Staff"), Trait("Tur", "Entegrasyon")]
    public async Task ChangeRoleFromManager_ClearsApprovalPinHash()
    {
        // Verilen
        int staffId;
        var username = $"mgr_{Guid.NewGuid():N}"[..15];
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Staff>>();
            var staff = new Staff
            {
                Username = username,
                FullName = "Eski Müdür",
                Role = StaffRole.Manager,
                PasswordHash = string.Empty,
                IsActive = true
            };
            staff.PasswordHash = hasher.HashPassword(staff, "Password123!");
            staff.ApprovalPinHash = hasher.HashPassword(staff, "1234");
            db.Staff.Add(staff);
            await db.SaveChangesAsync();
            staffId = staff.Id;
        }

        await LoginAsNewStaffAsync(StaffRole.Manager, "yon");

        // Ne zaman
        var patchResp = await _client.PatchAsJsonAsync($"/api/staff/{staffId}", new { role = "Cashier" });
        patchResp.EnsureSuccessStatusCode();

        // O zaman
        using var verifyScope = _factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var updated = await verifyDb.Staff.FindAsync(staffId);
        Assert.Equal(StaffRole.Cashier, updated!.Role);
        Assert.Null(updated.ApprovalPinHash);
    }
}
