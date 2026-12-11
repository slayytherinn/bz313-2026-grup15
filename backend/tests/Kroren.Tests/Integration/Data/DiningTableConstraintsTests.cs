using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// Masa tablosunun (dining_tables) kısıtları gerçek PostgreSQL'de (docs/CONTRACT.md Bölüm 3).
/// Testler aynı veritabanını paylaşır; her test kendi masa numaralarını ve QR anahtarlarını kullanır.
/// </summary>
public class DiningTableConstraintsTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>, IDisposable
{
    private readonly IServiceScope _scope = factory.Services.CreateScope();
    private AppDbContext Db => _scope.ServiceProvider.GetRequiredService<AppDbContext>();

    public void Dispose() => _scope.Dispose();

    // Testlere özgü 22 karakterlik QR anahtarı: "test-qr-anahtari-" (17) + 5 rakam.
    private static string Qr(int n) => $"test-qr-anahtari-{n:D5}";

    [Fact(DisplayName = "B3-DiningTable · Aynı numarada ikinci masa yazılamaz")]
    [Trait("Kural", "B3-DiningTable"), Trait("Tur", "Entegrasyon")]
    public async Task SameNo_IsRejected()
    {
        // Verilen: 7 numaralı masa
        Db.DiningTables.Add(new DiningTable { No = 7, QrKey = Qr(1) });
        await Db.SaveChangesAsync();

        // Ne zaman: başka QR anahtarıyla ikinci bir 7 numaralı masa kaydedilince
        Db.DiningTables.Add(new DiningTable { No = 7, QrKey = Qr(2) });

        // O zaman: masa numarası kuralı reddeder
        await ConstraintAssert.RejectedByAsync(Db, "ux_dining_tables_no");
    }

    [Fact(DisplayName = "B3-DiningTable · Aynı QR anahtarı iki masada olamaz")]
    [Trait("Kural", "B3-DiningTable"), Trait("Tur", "Entegrasyon")]
    public async Task SameQrKey_IsRejected()
    {
        // Verilen: QR anahtarı sözleşme Bölüm 9'daki değer olan masa
        Db.DiningTables.Add(new DiningTable { No = 8, QrKey = "k7Qm2xR9vLp4Tn8wYb3Hs1" });
        await Db.SaveChangesAsync();

        // Ne zaman: aynı anahtarla başka bir masa kaydedilince
        Db.DiningTables.Add(new DiningTable { No = 9, QrKey = "k7Qm2xR9vLp4Tn8wYb3Hs1" });

        // O zaman: QR anahtarı kuralı reddeder
        await ConstraintAssert.RejectedByAsync(Db, "ux_dining_tables_qr_key");
    }

    [Fact(DisplayName = "B3-DiningTable · Sınır: 0 numaralı masa yazılamaz")]
    [Trait("Kural", "B3-DiningTable"), Trait("Tur", "Entegrasyon")]
    public async Task NoZero_IsRejected()
    {
        // Verilen ve Ne zaman: 0 numaralı masa kaydedilince
        Db.DiningTables.Add(new DiningTable { No = 0, QrKey = Qr(3) });

        // O zaman: "sıfırdan büyük" kuralı reddeder
        await ConstraintAssert.RejectedByAsync(Db, "ck_dining_tables_no_positive");
    }

    [Fact(DisplayName = "B3-DiningTable · Sınır: 1 numaralı masa yazılır")]
    [Trait("Kural", "B3-DiningTable"), Trait("Tur", "Entegrasyon")]
    public async Task NoOne_IsAccepted()
    {
        // Verilen ve Ne zaman: 1 numaralı masa kaydedilince
        Db.DiningTables.Add(new DiningTable { No = 1, QrKey = Qr(4) });
        await Db.SaveChangesAsync();

        // O zaman: masa veritabanında
        Assert.True(Db.DiningTables.Any(t => t.No == 1));
    }

    [Fact(DisplayName = "B3-DiningTable · Sınır: 21 karakterlik QR anahtarı yazılamaz")]
    [Trait("Kural", "B3-DiningTable"), Trait("Tur", "Entegrasyon")]
    public async Task QrKey21Chars_IsRejected()
    {
        // Verilen ve Ne zaman: 21 karakterlik anahtarla masa kaydedilince
        Db.DiningTables.Add(new DiningTable { No = 21, QrKey = "test-qr-anahtari-0005" });

        // O zaman: uzunluk kuralı reddeder
        await ConstraintAssert.RejectedByAsync(Db, "ck_dining_tables_qr_key_length");
    }

    [Fact(DisplayName = "B3-DiningTable · Sınır: 22 karakterlik QR anahtarı yazılır")]
    [Trait("Kural", "B3-DiningTable"), Trait("Tur", "Entegrasyon")]
    public async Task QrKey22Chars_IsAccepted()
    {
        // Verilen ve Ne zaman: 22 karakterlik anahtarla masa kaydedilince
        Db.DiningTables.Add(new DiningTable { No = 22, QrKey = Qr(6) });
        await Db.SaveChangesAsync();

        // O zaman: masa veritabanında
        Assert.True(Db.DiningTables.Any(t => t.No == 22));
    }
}