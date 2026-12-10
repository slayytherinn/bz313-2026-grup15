using System.Text;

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
        return 0;
    }
}
