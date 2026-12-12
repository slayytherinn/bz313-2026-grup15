using System.Security.Cryptography;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Data.Seed;

/// <summary>
/// Deneme verisini (DevelopmentSeedData) veritabanına yazar. Yalnızca menü, masa ve personel tabloları boşsa yazar;
/// ikinci çağrı bir şey yapmaz. Ne zaman çağrılacağına DevelopmentSeedExtensions karar verir (docs/CONTRACT.md Bölüm 9).
/// Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public sealed class DevelopmentSeeder(AppDbContext db, IPasswordHasher<Staff> passwordHasher)
{
    private const int QrKeyLength = 22;
    private const string QrKeyAlphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

    /// <returns>Veri yazıldıysa true; tablolardan biri boş değilse false.</returns>
    public async Task<bool> SeedAsync(CancellationToken ct = default)
    {
        if (!await TablesAreEmptyAsync(ct))
            return false;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        db.DiningTables.AddRange(DevelopmentSeedData.Tables(NewQrKey));
        db.Categories.AddRange(DevelopmentSeedData.Categories());
        db.Products.AddRange(DevelopmentSeedData.Products());
        db.Ingredients.AddRange(DevelopmentSeedData.Ingredients());
        db.BundleItems.AddRange(DevelopmentSeedData.BundleItems());
        db.Staff.AddRange(DevelopmentSeedData.StaffMembers.Select(ToStaff));
        await db.SaveChangesAsync(ct);

        await AdvanceIdCountersAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    private async Task<bool> TablesAreEmptyAsync(CancellationToken ct) =>
        !await db.DiningTables.AnyAsync(ct)
        && !await db.Categories.AnyAsync(ct)
        && !await db.Products.AnyAsync(ct)
        && !await db.Ingredients.AnyAsync(ct)
        && !await db.Staff.AnyAsync(ct);

    private Staff ToStaff(DemoStaff person)
    {
        var staff = new Staff
        {
            Id = person.Id,
            Username = person.Username,
            FullName = person.FullName,
            Role = person.Role,
            PasswordHash = "",
        };
        staff.PasswordHash = passwordHasher.HashPassword(staff, DevelopmentSeedData.DemoPassword);
        if (person.Role == StaffRole.Manager)
            staff.ApprovalPinHash = passwordHasher.HashPassword(staff, DevelopmentSeedData.ManagerDemoApprovalPin);
        return staff;
    }

    /// <summary>Kimlikleri elle verdik; sayaçlar en büyük kimliğe taşınır ki yeni kayıt çakışmasın (kategori 6, ürün 502…).</summary>
    private async Task AdvanceIdCountersAsync(CancellationToken ct)
    {
        await AdvanceIdCounterAsync("dining_tables", await db.DiningTables.MaxAsync(t => t.Id, ct), ct);
        await AdvanceIdCounterAsync("categories", await db.Categories.MaxAsync(c => c.Id, ct), ct);
        await AdvanceIdCounterAsync("products", await db.Products.MaxAsync(p => p.Id, ct), ct);
        await AdvanceIdCounterAsync("ingredients", await db.Ingredients.MaxAsync(i => i.Id, ct), ct);
        await AdvanceIdCounterAsync("staff", await db.Staff.MaxAsync(s => s.Id, ct), ct);
    }

    private Task AdvanceIdCounterAsync(string table, int maxId, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT setval(pg_get_serial_sequence({table}, 'id'), {maxId})", ct);

    private static string NewQrKey() => RandomNumberGenerator.GetString(QrKeyAlphabet, QrKeyLength);
}
