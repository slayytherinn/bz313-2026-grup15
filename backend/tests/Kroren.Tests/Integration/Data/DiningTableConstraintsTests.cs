using Kroren.Api.Data.Entities;
using Kroren.Tests.Infrastructure;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// Masa tablosunun (dining_tables) kısıtları gerçek PostgreSQL'de (docs/CONTRACT.md Bölüm 3).
/// Testler aynı veritabanını paylaşır; her test kendi masa numaralarını ve QR anahtarlarını kullanır.
/// </summary>
public class DiningTableConstraintsTests(KrorenApiFactory factory) : DataTestBase(factory)
{
    [Fact(DisplayName = "B3-DiningTable · Aynı numarada ikinci masa yazılamaz")]
    [Trait("Kural", "B3-DiningTable"), Trait("Tur", "Entegrasyon")]
    public async Task SameNo_IsRejected()
    {
        // Verilen: 7 numaralı masa
        var db = NewDb();
        db.DiningTables.Add(new DiningTable { No = 7, QrKey = TestValues.QrKey(1) });
        await db.SaveChangesAsync();

        // Ne zaman: başka QR anahtarıyla ikinci bir 7 numaralı masa kaydedilince
        db.DiningTables.Add(new DiningTable { No = 7, QrKey = TestValues.QrKey(2) });

        // O zaman: masa numarası kuralı reddeder
        await ConstraintAssert.RejectedByAsync(db, "ux_dining_tables_no");
    }

    [Fact(DisplayName = "B3-DiningTable · Aynı QR anahtarı iki masada olamaz")]
    [Trait("Kural", "B3-DiningTable"), Trait("Tur", "Entegrasyon")]
    public async Task SameQrKey_IsRejected()
    {
        // Verilen: QR anahtarı sözleşme Bölüm 9'daki değer olan masa
        var db = NewDb();
        db.DiningTables.Add(new DiningTable { No = 8, QrKey = "k7Qm2xR9vLp4Tn8wYb3Hs1" });
        await db.SaveChangesAsync();

        // Ne zaman: aynı anahtarla başka bir masa kaydedilince
        db.DiningTables.Add(new DiningTable { No = 9, QrKey = "k7Qm2xR9vLp4Tn8wYb3Hs1" });

        // O zaman: QR anahtarı kuralı reddeder
        await ConstraintAssert.RejectedByAsync(db, "ux_dining_tables_qr_key");
    }

    [Fact(DisplayName = "B3-DiningTable · Sınır: 0 numaralı masa yazılamaz")]
    [Trait("Kural", "B3-DiningTable"), Trait("Tur", "Entegrasyon")]
    public async Task NoZero_IsRejected()
    {
        // Verilen ve Ne zaman: 0 numaralı masa kaydedilince
        var db = NewDb();
        db.DiningTables.Add(new DiningTable { No = 0, QrKey = TestValues.QrKey(3) });

        // O zaman: "sıfırdan büyük" kuralı reddeder
        await ConstraintAssert.RejectedByAsync(db, "ck_dining_tables_no_positive");
    }

    [Fact(DisplayName = "B3-DiningTable · Sınır: 1 numaralı masa yazılır")]
    [Trait("Kural", "B3-DiningTable"), Trait("Tur", "Entegrasyon")]
    public async Task NoOne_IsAccepted()
    {
        // Verilen ve Ne zaman: 1 numaralı masa kaydedilince
        var db = NewDb();
        db.DiningTables.Add(new DiningTable { No = 1, QrKey = TestValues.QrKey(4) });
        await db.SaveChangesAsync();

        // O zaman: masa veritabanında
        Assert.True(db.DiningTables.Any(t => t.No == 1));
    }

    [Fact(DisplayName = "B3-DiningTable · Sınır: 21 karakterlik QR anahtarı yazılamaz")]
    [Trait("Kural", "B3-DiningTable"), Trait("Tur", "Entegrasyon")]
    public async Task QrKey21Chars_IsRejected()
    {
        // Verilen ve Ne zaman: 21 karakterlik anahtarla masa kaydedilince
        var db = NewDb();
        db.DiningTables.Add(new DiningTable { No = 21, QrKey = "test-qr-anahtari-0005" });

        // O zaman: uzunluk kuralı reddeder
        await ConstraintAssert.RejectedByAsync(db, "ck_dining_tables_qr_key_length");
    }

    [Fact(DisplayName = "B3-DiningTable · Sınır: 22 karakterlik QR anahtarı yazılır")]
    [Trait("Kural", "B3-DiningTable"), Trait("Tur", "Entegrasyon")]
    public async Task QrKey22Chars_IsAccepted()
    {
        // Verilen ve Ne zaman: 22 karakterlik anahtarla masa kaydedilince
        var db = NewDb();
        db.DiningTables.Add(new DiningTable { No = 22, QrKey = TestValues.QrKey(6) });
        await db.SaveChangesAsync();

        // O zaman: masa veritabanında
        Assert.True(db.DiningTables.Any(t => t.No == 22));
    }
}
