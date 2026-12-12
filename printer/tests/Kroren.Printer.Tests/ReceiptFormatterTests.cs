using System.Text.Json;
using Kroren.Printer.Receipts;

namespace Kroren.Printer.Tests;

/// <summary>
/// Fiş metninin üretimi (CONTRACT Bölüm 8 ve 8.1). Veriler Bölüm 9'daki ortak deneme verisidir:
/// Masa 7, sipariş 42, fiş işi 9001, 2 × Mercimek Çorbası (Limonsuz) + 1 × Ayran.
/// </summary>
public class ReceiptFormatterTests
{
    private static readonly DateTimeOffset CreatedAt = DateTimeOffset.Parse("2026-12-05T16:43:10Z");
    private static readonly string Line = new('-', 32);

    private static PrintJobLine Item(string name, int quantity, int? previousQuantity = null,
        string[]? removed = null, BundleItem[]? bundle = null)
        => new(name, quantity, previousQuantity, removed ?? [], bundle ?? []);

    private static PrintJob Job(PrintJobType type, string? note, params PrintJobLine[] lines)
        => new(9001, type, 42, 7, null, CreatedAt, lines, note);

    private static string Text(params string[] lines) => string.Join("\n", lines) + "\n";

    [Fact(DisplayName = "H6 AC1 · Fişte masa numarası, ürünler, adetler ve saat yazar, fiyat yazmaz")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC1"), Trait("Tur", "Birim")]
    public void Format_NewJob_PrintsTableItemsQuantitiesAndTime()
    {
        // Verilen: Masa 7'nin onaylanan siparişi
        var job = Job(PrintJobType.New, "Çorbalar sıcak olsun.",
            Item("Mercimek Çorbası", 2, removed: ["Limon"]),
            Item("Ayran", 1));

        // Ne zaman: fiş metni üretilir
        var text = new ReceiptFormatter().Format(job);

        // O zaman: metin birebir beklenen fiştir (saat İstanbul saatiyle, fiyat yok)
        Assert.Equal(Text(
            "MASA 7",
            "Sipariş: 42",
            "Saat: 05.12.2026 19:43",
            Line,
            "2 × Mercimek Çorbası",
            "  - Limonsuz",
            "1 × Ayran",
            Line,
            "Not: Çorbalar sıcak olsun."), text);
    }

    [Fact(DisplayName = "H6 AC1 · Saat UTC'den İstanbul saatine çevrilir, gün sınırı da doğru geçer")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC1"), Trait("Tur", "Birim")]
    public void Format_ConvertsUtcToIstanbulTime_AcrossMidnight()
    {
        // Verilen: UTC 31.12.2026 21:30'da oluşan fiş işi (İstanbul'da gece yarısını geçmiş)
        var job = Job(PrintJobType.New, null, Item("Ayran", 1))
            with { CreatedAt = DateTimeOffset.Parse("2026-12-31T21:30:00Z") };

        // Ne zaman: fiş metni üretilir
        var text = new ReceiptFormatter().Format(job);

        // O zaman: saat ertesi günün 00:30'u olarak basılır
        Assert.Contains("Saat: 01.01.2027 00:30\n", text);
    }

    [Fact(DisplayName = "H6 AC1 · Sözleşmedeki JSON örneği okunur ve Türkçe karakterler korunur")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC1"), Trait("Tur", "Birim")]
    public void Format_ContractJsonExample_KeepsTurkishCharacters()
    {
        // Verilen: CONTRACT Bölüm 8'deki PrintJob örneği
        const string json = """
            {
              "id": 9001,
              "type": "New",
              "orderId": 42,
              "tableNo": 7,
              "previousTableNo": null,
              "createdAt": "2026-12-05T16:43:10Z",
              "lines": [
                { "name": "Mercimek Çorbası", "quantity": 2, "previousQuantity": null, "removedIngredients": ["Limon"], "bundleItems": [] },
                { "name": "Ayran", "quantity": 1, "previousQuantity": null, "removedIngredients": [], "bundleItems": [] }
              ],
              "note": "Çorbalar sıcak olsun."
            }
            """;

        // Ne zaman: JSON okunur ve fiş metni üretilir
        var job = JsonSerializer.Deserialize<PrintJob>(json, PrintJobJson.Options)!;
        var text = new ReceiptFormatter().Format(job);

        // O zaman: alanlar doğru okunur, Türkçe karakterler bozulmaz
        Assert.Equal(9001, job.Id);
        Assert.Equal(PrintJobType.New, job.Type);
        Assert.Contains("2 × Mercimek Çorbası\n  - Limonsuz\n", text);
        Assert.Contains("Not: Çorbalar sıcak olsun.", text);
    }

    [Fact(DisplayName = "B8-1 · Düzeltme fişi DÜZELTME başlığı, adet değişimi ve satır iptaliyle basılır")]
    [Trait("Kural", "B8-1"), Trait("Tur", "Birim")]
    public void Format_UpdateJob_PrintsHeaderQuantityChangeAndLineCancel()
    {
        // Verilen: Ayran 2'den 1'e indi, Mercimek Çorbası satırı kaldırıldı
        var job = Job(PrintJobType.Update, "Müşteri vazgeçti.",
            Item("Ayran", 1, previousQuantity: 2),
            Item("Mercimek Çorbası", 0, previousQuantity: 2));

        // Ne zaman: fiş metni üretilir
        var text = new ReceiptFormatter().Format(job);

        // O zaman: başlık, değişim ve iptal satırı sözleşmedeki biçimdedir
        Assert.StartsWith("DÜZELTME\nMASA 7\n", text);
        Assert.Contains("\nAyran: 2 → 1\n", text);
        Assert.Contains("\nİPTAL: 2 × Mercimek Çorbası\n", text);
        Assert.EndsWith("Neden: Müşteri vazgeçti.\n", text);
    }

    [Fact(DisplayName = "B8-1 · İptal fişi İPTAL başlığıyla ve iptalden önceki adetle basılır")]
    [Trait("Kural", "B8-1"), Trait("Tur", "Birim")]
    public void Format_CancelJob_PrintsHeaderAndPreviousQuantities()
    {
        // Verilen: siparişin tamamı iptal edildi (quantity = 0, previousQuantity = eski adet)
        var job = Job(PrintJobType.Cancel, "Müşteri ayrıldı.",
            Item("Mercimek Çorbası", 0, previousQuantity: 2, removed: ["Limon"]),
            Item("Ayran", 0, previousQuantity: 1));

        // Ne zaman: fiş metni üretilir
        var text = new ReceiptFormatter().Format(job);

        // O zaman: her satır "İPTAL: eski adet × ürün" olarak basılır
        Assert.StartsWith("İPTAL\nMASA 7\n", text);
        Assert.Contains("\nİPTAL: 2 × Mercimek Çorbası\n  - Limonsuz\n", text);
        Assert.Contains("\nİPTAL: 1 × Ayran\n", text);
        Assert.EndsWith("Neden: Müşteri ayrıldı.\n", text);
    }

    [Fact(DisplayName = "B8-1 · Masa aktarma fişinde kaynak ve hedef masa yazar")]
    [Trait("Kural", "B8-1"), Trait("Tur", "Birim")]
    public void Format_TransferJob_PrintsSourceAndTargetTables()
    {
        // Verilen: 1 Ayran Masa 3'ten Masa 5'e aktarıldı
        var job = Job(PrintJobType.Transfer, null, Item("Ayran", 1))
            with { OrderId = null, TableNo = 5, PreviousTableNo = 3 };

        // Ne zaman: fiş metni üretilir
        var text = new ReceiptFormatter().Format(job);

        // O zaman: başlıkta iki masa, altında hedef masa ve aktarılan satır yazar
        Assert.StartsWith("MASA DEĞİŞİKLİĞİ: Masa 3 → Masa 5\nMASA 5\n", text);
        Assert.Contains("\n1 × Ayran\n", text);
    }

    [Fact(DisplayName = "B8-1 · Aktarma fişinde orderId boş gelir, fiş sipariş numarası olmadan basılır")]
    [Trait("Kural", "B8-1"), Trait("Tur", "Birim")]
    public void Format_TransferJsonWithNullOrderId_PrintsWithoutOrderNumber()
    {
        // Verilen: CONTRACT 0.6'ya göre aktarma fişi (orderId = null)
        const string json = """
            {
              "id": 9002,
              "type": "Transfer",
              "orderId": null,
              "tableNo": 5,
              "previousTableNo": 3,
              "createdAt": "2026-12-05T17:10:00Z",
              "lines": [
                { "name": "Ayran", "quantity": 1, "previousQuantity": null, "removedIngredients": [], "bundleItems": [] }
              ],
              "note": null
            }
            """;

        // Ne zaman: JSON okunur ve fiş metni üretilir
        var job = JsonSerializer.Deserialize<PrintJob>(json, PrintJobJson.Options)!;
        var text = new ReceiptFormatter().Format(job);

        // O zaman: okuma hata vermez, fişte "Sipariş:" satırı olmaz
        Assert.Null(job.OrderId);
        Assert.StartsWith("MASA DEĞİŞİKLİĞİ: Masa 3 → Masa 5\nMASA 5\nSaat: 05.12.2026 20:10\n", text);
        Assert.DoesNotContain("Sipariş:", text);
    }

    [Fact(DisplayName = "B8-1 · Paket menünün içeriği satırın altına basılır")]
    [Trait("Kural", "B8-1"), Trait("Tur", "Birim")]
    public void Format_BundleLine_PrintsBundleItemsUnderLine()
    {
        // Verilen: 1 × Döner + Ayran Menü (1 Tavuk Döner, 1 Ayran)
        var job = Job(PrintJobType.New, null,
            Item("Döner + Ayran Menü", 1, bundle: [new("Tavuk Döner", 1), new("Ayran", 1)]));

        // Ne zaman: fiş metni üretilir
        var text = new ReceiptFormatter().Format(job);

        // O zaman: içerik satırın hemen altında listelenir, not satırı basılmaz
        Assert.Contains("\n1 × Döner + Ayran Menü\n  • 1 × Tavuk Döner\n  • 1 × Ayran\n", text);
        Assert.DoesNotContain("Not:", text);
    }

    [Theory(DisplayName = "B8-1 · Çıkarılan malzeme ünlü uyumuna göre -sız/-siz/-suz/-süz alır")]
    [Trait("Kural", "B8-1"), Trait("Tur", "Birim")]
    [InlineData("Limon", "Limonsuz")]
    [InlineData("Yoğurt", "Yoğurtsuz")]
    [InlineData("Soğan", "Soğansız")]
    [InlineData("Domates", "Domatessiz")]
    [InlineData("Biber", "Bibersiz")]
    [InlineData("Süt", "Sütsüz")]
    [InlineData("Acı Sos", "Acı Sossuz")]
    public void Without_AddsSuffixByVowelHarmony(string ingredient, string expected)
    {
        // Verilen: çıkarılan malzemenin adı
        // Ne zaman: fişte basılacak hâli üretilir
        var result = ReceiptFormatter.Without(ingredient);

        // O zaman: doğru ek gelir
        Assert.Equal(expected, result);
    }
}
