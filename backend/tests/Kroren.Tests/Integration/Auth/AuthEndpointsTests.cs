using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Auth;

/// <summary>
/// POST /api/auth/login ve GET /api/auth/me (CONTRACT Bölüm 5.2).
/// Testler aynı veritabanını paylaşır; her test kendi kullanıcı adını kullanır.
/// </summary>
public class AuthEndpointsTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private const string Password = "dogru-parola-123";

    private async Task AddStaffAsync(string username, StaffRole role, bool isActive = true)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Staff>>();

        var staff = new Staff
        {
            Username = username,
            FullName = "Deneme " + username,
            Role = role,
            PasswordHash = "",
            IsActive = isActive,
        };
        staff.PasswordHash = hasher.HashPassword(staff, Password);

        db.Staff.Add(staff);
        await db.SaveChangesAsync();
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string username, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { username, password });

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    [Fact(DisplayName = "H14 AC1 · Doğru kullanıcı adı ve parolayla giriş token ve kullanıcı bilgisi döner")]
    [Trait("Hikaye", "H14"), Trait("AC", "AC1"), Trait("Tur", "Entegrasyon")]
    public async Task Login_WithCorrectPassword_ReturnsToken()
    {
        // Verilen
        await AddStaffAsync("kasa-giris", StaffRole.Cashier);
        var client = factory.CreateClient();

        // Ne zaman
        var response = await LoginAsync(client, "kasa-giris", Password);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.False(string.IsNullOrEmpty(body.GetProperty("accessToken").GetString()));
        Assert.True(body.TryGetProperty("expiresAt", out _));
        Assert.Equal("kasa-giris", body.GetProperty("user").GetProperty("username").GetString());
        Assert.Equal("Cashier", body.GetProperty("user").GetProperty("role").GetString());
    }

    [Fact(DisplayName = "H14 AC1 · Fiş programı (Printer) da giriş yapabilir")]
    [Trait("Hikaye", "H14"), Trait("AC", "AC1"), Trait("Tur", "Entegrasyon")]
    public async Task Login_AsPrinter_Works()
    {
        // Verilen
        await AddStaffAsync("yazici-giris", StaffRole.Printer);
        var client = factory.CreateClient();

        // Ne zaman
        var response = await LoginAsync(client, "yazici-giris", Password);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("Printer", body.GetProperty("user").GetProperty("role").GetString());
    }

    [Fact(DisplayName = "H14 AC2 · Yanlış parolayla giriş 401 INVALID_CREDENTIALS döner")]
    [Trait("Hikaye", "H14"), Trait("AC", "AC2"), Trait("Tur", "Entegrasyon")]
    public async Task Login_WithWrongPassword_Returns401()
    {
        // Verilen
        await AddStaffAsync("kasa-yanlis", StaffRole.Cashier);
        var client = factory.CreateClient();

        // Ne zaman
        var response = await LoginAsync(client, "kasa-yanlis", "yanlis-parola");

        // O zaman
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(ErrorCodes.InvalidCredentials, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "H14 AC2 · Olmayan kullanıcıyla giriş de aynı 401 cevabını alır")]
    [Trait("Hikaye", "H14"), Trait("AC", "AC2"), Trait("Tur", "Entegrasyon")]
    public async Task Login_WithUnknownUser_Returns401()
    {
        // Verilen
        var client = factory.CreateClient();

        // Ne zaman
        var response = await LoginAsync(client, "boyle-biri-yok", Password);

        // O zaman
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(ErrorCodes.InvalidCredentials, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "H14 AC2 · Pasif personel doğru parolayla da giriş yapamaz")]
    [Trait("Hikaye", "H14"), Trait("AC", "AC2"), Trait("Tur", "Entegrasyon")]
    public async Task Login_WithInactiveStaff_Returns401()
    {
        // Verilen
        await AddStaffAsync("kasa-pasif", StaffRole.Cashier, isActive: false);
        var client = factory.CreateClient();

        // Ne zaman
        var response = await LoginAsync(client, "kasa-pasif", Password);

        // O zaman
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(ErrorCodes.InvalidCredentials, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "H14 AC1 · Girişten alınan token ile /me kullanıcının bilgisini döner")]
    [Trait("Hikaye", "H14"), Trait("AC", "AC1"), Trait("Tur", "Entegrasyon")]
    public async Task Me_WithLoginToken_ReturnsUser()
    {
        // Verilen
        await AddStaffAsync("kasa-me", StaffRole.Cashier);
        var client = factory.CreateClient();
        var login = await ReadJsonAsync(await LoginAsync(client, "kasa-me", Password));
        var token = login.GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Ne zaman
        var response = await client.GetAsync("/api/auth/me");

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("kasa-me", body.GetProperty("username").GetString());
        Assert.Equal("Deneme kasa-me", body.GetProperty("fullName").GetString());
        Assert.Equal("Cashier", body.GetProperty("role").GetString());
    }

    [Fact(DisplayName = "H14 AC3 · Token olmadan /me 401 döner")]
    [Trait("Hikaye", "H14"), Trait("AC", "AC3"), Trait("Tur", "Entegrasyon")]
    public async Task Me_WithoutToken_Returns401()
    {
        // Verilen
        var client = factory.CreateClient();

        // Ne zaman
        var response = await client.GetAsync("/api/auth/me");

        // O zaman
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "H14 AC3 · Müşteri (masa oturumu) token'ıyla /me 401 döner")]
    [Trait("Hikaye", "H14"), Trait("AC", "AC3"), Trait("Tur", "Entegrasyon")]
    public async Task Me_WithTableSessionToken_Returns401()
    {
        // Verilen
        var token = factory.Services.GetRequiredService<TokenService>()
            .CreateTableSessionToken(Guid.NewGuid(), tableId: 7, tableNo: 7).Token;
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Ne zaman
        var response = await client.GetAsync("/api/auth/me");

        // O zaman
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
