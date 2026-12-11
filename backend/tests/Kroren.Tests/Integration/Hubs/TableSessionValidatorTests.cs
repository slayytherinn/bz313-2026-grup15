using System.Security.Claims;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Hubs;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Hubs;

/// <summary>
/// Ö3: İptal edilmiş masa oturumunun hub'dan reddi.
/// CONTRACT.md Bölüm 4, madde 19.
/// Gerçek PostgreSQL kullanır (KrorenApiFactory).
/// </summary>
public class TableSessionValidatorTests(KrorenApiFactory factory)
    : IClassFixture<KrorenApiFactory>
{
    // ─── Yardımcı ────────────────────────────────────────────────────────────

    private AppDbContext CreateDb()
    {
        var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<AppDbContext>();
    }

    /// <summary>
    /// Testlerde TableSession için gereken DiningTable kaydını ekler.
    /// CONTRACT.md Bölüm 9: Masa 7, QR anahtarı en az 22 karakter.
    /// </summary>
    private static async Task<int> SeedTableAsync(AppDbContext db)
    {
        var table = new DiningTable
        {
            No = new Random().Next(100, 999), // çakışma olmasin diye rastgele
            QrKey = Guid.NewGuid().ToString("N"), // 32 karakter, kural: >= 22
            IsActive = true,
        };
        db.DiningTables.Add(table);
        await db.SaveChangesAsync();
        return table.Id;
    }

    private static ClaimsPrincipal TableSessionUser(Guid sessionId, int tableId = 7)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Role, "TableSession"),
            new(ClaimTypes.NameIdentifier, sessionId.ToString()),
            new("table_id", tableId.ToString()),
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    private static ClaimsPrincipal StaffUser(string role)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Role, role),
            new(ClaimTypes.NameIdentifier, "1"),
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    // ─── Geçerli oturum ──────────────────────────────────────────────────────

    [Fact(DisplayName = "Ö3 · Geçerli TableSession → oturum kabul edilir")]
    [Trait("Hikaye", "H5")]
    [Trait("Kural", "B4-19")]
    public async Task IsValid_WhenSessionNotRevoked_ReturnsTrue()
    {
        // Verilen
        await using var db = CreateDb();
        var tableId = await SeedTableAsync(db);
        var sessionId = Guid.NewGuid();

        db.TableSessions.Add(new TableSession
        {
            Id = sessionId,
            TableId = tableId,
            CreatedAt = DateTimeOffset.UtcNow,
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(3),
            RevokedAt = null,
            RevokeReason = null,
        });
        await db.SaveChangesAsync();

        var validator = new TableSessionValidator(db);

        // Ne zaman
        var result = await validator.IsValidAsync(TableSessionUser(sessionId, tableId));

        // O zaman
        Assert.True(result);
    }

    // ─── İptal edilmiş oturum ─────────────────────────────────────────────────

    [Fact(DisplayName = "Ö3 · RevokedAt dolu TableSession → oturum reddedilir")]
    [Trait("Hikaye", "H5")]
    [Trait("Kural", "B4-19")]
    public async Task IsValid_WhenSessionRevoked_ReturnsFalse()
    {
        // Verilen
        await using var db = CreateDb();
        var tableId = await SeedTableAsync(db);
        var sessionId = Guid.NewGuid();

        db.TableSessions.Add(new TableSession
        {
            Id = sessionId,
            TableId = tableId,
            CreatedAt = DateTimeOffset.UtcNow,
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(3),
            // RevokedAt ve RevokeReason birlikte dolu olmalı (ck_table_sessions_revoked)
            RevokedAt = DateTimeOffset.UtcNow.AddMinutes(-5),
            RevokeReason = SessionEndReason.BillClosed,
        });
        await db.SaveChangesAsync();

        var validator = new TableSessionValidator(db);

        // Ne zaman
        var result = await validator.IsValidAsync(TableSessionUser(sessionId, tableId));

        // O zaman
        Assert.False(result);
    }

    // ─── Oturum bulunamadı ────────────────────────────────────────────────────

    [Fact(DisplayName = "Ö3 · TableSession DB'de yok → oturum reddedilir")]
    [Trait("Hikaye", "H5")]
    [Trait("Kural", "B4-19")]
    public async Task IsValid_WhenSessionNotFound_ReturnsFalse()
    {
        // Verilen — var olmayan id
        await using var db = CreateDb();
        var validator = new TableSessionValidator(db);

        // Ne zaman
        var result = await validator.IsValidAsync(TableSessionUser(Guid.NewGuid()));

        // O zaman
        Assert.False(result);
    }

    // ─── Personel rolleri için kontrol atlanır ────────────────────────────────

    [Fact(DisplayName = "Ö3 · Manager rolü → oturum kontrolü yapılmaz, kabul edilir")]
    [Trait("Hikaye", "H5")]
    [Trait("Kural", "B4-19")]
    public async Task IsValid_WhenManagerRole_ReturnsTrue()
    {
        // Verilen
        await using var db = CreateDb();
        var validator = new TableSessionValidator(db);

        // Ne zaman
        var result = await validator.IsValidAsync(StaffUser("Manager"));

        // O zaman
        Assert.True(result);
    }

    [Fact(DisplayName = "Ö3 · Printer rolü → oturum kontrolü yapılmaz, kabul edilir")]
    [Trait("Hikaye", "H5")]
    [Trait("Kural", "B4-19")]
    public async Task IsValid_WhenPrinterRole_ReturnsTrue()
    {
        // Verilen
        await using var db = CreateDb();
        var validator = new TableSessionValidator(db);

        // Ne zaman
        var result = await validator.IsValidAsync(StaffUser("Printer"));

        // O zaman
        Assert.True(result);
    }
}
