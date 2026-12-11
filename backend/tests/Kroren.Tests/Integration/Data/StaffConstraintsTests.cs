using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// Personel (staff) ve gün sonu raporu (daily_reports) tablolarının kısıtları (docs/CONTRACT.md Bölüm 3).
/// Testler aynı veritabanını paylaşır; her test kendi kullanıcı adlarını ve tarihlerini kullanır.
/// </summary>
public class StaffConstraintsTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>, IDisposable
{
    private readonly List<IServiceScope> _scopes = [];

    // Her çağrı ayrı bir bağlam verir: aynı anahtarlı kaydı ikinci kez denemek ayrı bağlam ister.
    private AppDbContext NewDb()
    {
        var scope = factory.Services.CreateScope();
        _scopes.Add(scope);
        return scope.ServiceProvider.GetRequiredService<AppDbContext>();
    }

    public void Dispose() => _scopes.ForEach(scope => scope.Dispose());

    private static Staff Person(string username, StaffRole role, string? pinHash = null) => new()
    {
        Username = username,
        FullName = "Deneme Personel",
        Role = role,
        PasswordHash = "test-ozet",
        ApprovalPinHash = pinHash,
    };

    [Fact(DisplayName = "B3-Staff · Aynı kullanıcı adıyla ikinci personel yazılamaz")]
    [Trait("Kural", "B3-Staff"), Trait("Tur", "Entegrasyon")]
    public async Task SameUsername_IsRejected()
    {
        // Verilen: kasa1 kullanıcı adlı kasiyer
        var db = NewDb();
        db.Staff.Add(Person("kasa1", StaffRole.Cashier));
        await db.SaveChangesAsync();

        // Ne zaman: aynı kullanıcı adıyla bir garson kaydedilince
        db.Staff.Add(Person("kasa1", StaffRole.Waiter));

        // O zaman: kullanıcı adı kuralı reddeder
        await ConstraintAssert.RejectedByAsync(db, "ux_staff_username");
    }

    [Fact(DisplayName = "B3-Staff · Garsona yönetici onay PIN'i yazılamaz")]
    [Trait("Kural", "B3-Staff"), Trait("Kural", "B4-M38"), Trait("Tur", "Entegrasyon")]
    public async Task WaiterWithApprovalPin_IsRejected()
    {
        // Verilen ve Ne zaman: onay PIN'i özeti dolu bir garson kaydedilince
        var db = NewDb();
        db.Staff.Add(Person("garson-pin", StaffRole.Waiter, pinHash: "pin-ozet"));

        // O zaman: "PIN yalnızca yöneticide" kuralı reddeder
        await ConstraintAssert.RejectedByAsync(db, "ck_staff_approval_pin_manager");
    }

    [Fact(DisplayName = "B3-Staff · Yöneticiye onay PIN'i yazılır")]
    [Trait("Kural", "B3-Staff"), Trait("Kural", "B4-M38"), Trait("Tur", "Entegrasyon")]
    public async Task ManagerWithApprovalPin_IsAccepted()
    {
        // Verilen ve Ne zaman: onay PIN'i özeti dolu bir yönetici kaydedilince
        var db = NewDb();
        db.Staff.Add(Person("yonetici-pin", StaffRole.Manager, pinHash: "pin-ozet"));
        await db.SaveChangesAsync();

        // O zaman: yönetici PIN'iyle birlikte veritabanında
        Assert.True(NewDb().Staff.Any(s => s.Username == "yonetici-pin" && s.ApprovalPinHash != null));
    }

    [Fact(DisplayName = "B3-Staff · Sözleşmede olmayan rol yazılamaz")]
    [Trait("Kural", "B3-Staff"), Trait("Tur", "Entegrasyon")]
    public async Task UnknownRole_IsRejected()
    {
        // Verilen ve Ne zaman: rolü sözleşmedeki dört değerden biri olmayan personel kaydedilince
        var db = NewDb();
        db.Staff.Add(Person("bilinmeyen-rol", (StaffRole)99));

        // O zaman: rol kuralı reddeder ('99' metni listede yok)
        await ConstraintAssert.RejectedByAsync(db, "ck_staff_role");
    }

    [Fact(DisplayName = "B3-DailyReport · Aynı iş günü iki kez kapatılamaz")]
    [Trait("Kural", "B3-DailyReport"), Trait("Kural", "B4-M44"), Trait("Tur", "Entegrasyon")]
    public async Task SameBusinessDate_IsRejected()
    {
        // Verilen: 6 Aralık iş günü yönetici tarafından kapatılmış
        var db = NewDb();
        var manager = Person("yonetici-rapor", StaffRole.Manager);
        db.Staff.Add(manager);
        db.DailyReports.Add(new DailyReport
        {
            BusinessDate = new DateOnly(2026, 12, 6),
            ClosedAt = new DateTimeOffset(2026, 12, 6, 23, 30, 0, TimeSpan.Zero),
            ClosedBy = manager,
            Payload = JsonDocument.Parse("{}"),
        });
        await db.SaveChangesAsync();

        // Ne zaman: aynı gün için ikinci "Günü kapat" isteği kaydedilince (ayrı bağlam)
        var second = NewDb();
        second.DailyReports.Add(new DailyReport
        {
            BusinessDate = new DateOnly(2026, 12, 6),
            ClosedAt = new DateTimeOffset(2026, 12, 6, 23, 45, 0, TimeSpan.Zero),
            ClosedByStaffId = manager.Id,
            Payload = JsonDocument.Parse("{}"),
        });

        // O zaman: birincil anahtar (iş günü) reddeder
        await ConstraintAssert.RejectedByAsync(second, "pk_daily_reports");
    }
}