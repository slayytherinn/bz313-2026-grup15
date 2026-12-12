using System.Text;
using Kroren.Printer.Output;
using Kroren.Printer.Receipts;

namespace Kroren.Printer;

/// <summary>
/// Kasa bilgisayarında çalışan fiş programının giriş noktası (docs/CONTRACT.md Bölüm 8).
/// Sonraki görevler: S2 fiş metni (ReceiptFormatter), S3 çıktı katmanı (ESC/POS),
/// S4 sunucuya bağlanma ve sonuç bildirme.
/// </summary>
public static class Program
{
    public const string StartupMessage = "Kroren fiş programı başladı.";

    public static int Main(string[] args)
    {
        // Türkçe karakterlerin konsolda doğru görünmesi için.
        Console.OutputEncoding = Encoding.UTF8;
        Console.WriteLine(StartupMessage);

        // Deneme: "dotnet run -- --ornek" ortak deneme verisindeki fişi konsola basar (CONTRACT Bölüm 9).
        if (args.Contains("--ornek"))
        {
            new ConsoleReceiptOutput().PrintAsync(new ReceiptFormatter().Format(SampleJob)).GetAwaiter().GetResult();
        }

        return 0;
    }

    private static readonly PrintJob SampleJob = new(
        9001, PrintJobType.New, 42, 7, null, DateTimeOffset.Parse("2026-12-05T16:43:10Z"),
        [
            new("Mercimek Çorbası", 2, null, ["Limon"], []),
            new("Ayran", 1, null, [], []),
        ],
        "Çorbalar sıcak olsun.");
}
