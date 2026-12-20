using System.Text;
using Kroren.Printer.Output;
using Kroren.Printer.Processing;
using Kroren.Printer.Realtime;
using Kroren.Printer.Receipts;
using Kroren.Printer.Server;

namespace Kroren.Printer;

/// <summary>
/// Kasa bilgisayarında çalışan fiş programının giriş noktası (docs/CONTRACT.md Bölüm 8).
/// Ayarları okur, sunucuya bağlanır ve Ctrl+C'ye kadar gelen fişleri basar.
/// </summary>
public static class Program
{
    public const string StartupMessage = "Kroren fiş programı başladı.";

    public static async Task<int> Main(string[] args)
    {
        // Türkçe karakterlerin konsolda doğru görünmesi için.
        Console.OutputEncoding = Encoding.UTF8;
        Console.WriteLine(StartupMessage);

        // Deneme: "dotnet run -- --ornek" ortak deneme verisindeki fişi konsola basar (CONTRACT Bölüm 9).
        if (args.Contains("--ornek"))
        {
            await new ConsoleReceiptOutput().PrintAsync(new ReceiptFormatter().Format(SampleJob));
            return 0;
        }

        var settingsPath = FindSettingsFile(args);
        if (settingsPath is null)
        {
            Console.Error.WriteLine($"Ayar dosyası bulunamadı: {PrinterSettings.FileName} dosyasını printer/ klasörüne koyun ya da --ayar <yol> ile verin.");
            return 1;
        }

        try
        {
            var settings = PrinterSettings.Load(settingsPath);
            using var stop = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) =>
            {
                e.Cancel = true; // programı hemen öldürme; bağlantıyı düzgün kapat
                stop.Cancel();
            };

            using var http = new HttpClient();
            var client = new PrintServerClient(http, settings, TimeProvider.System);
            IReceiptOutput output = string.IsNullOrWhiteSpace(settings.PrinterHost)
                ? new ConsoleReceiptOutput()
                : new NetworkPrinterOutput(settings.PrinterHost, settings.PrinterPort);
            var processor = new PrintJobProcessor(
                client, output, new PrintedJobStore(PrintedJobsPath()), new ReceiptFormatter(settings.LineWidth), Console.Out);
            await using var feed = new SignalRPrintJobFeed(new Uri(settings.ServerUrl), async () => await client.GetTokenAsync());

            Console.WriteLine(output is ConsoleReceiptOutput
                ? "Yazıcı adresi (printerHost) boş: fişler konsola basılacak."
                : $"Yazıcı: {settings.PrinterHost}:{settings.PrinterPort}");
            Console.WriteLine("Durdurmak için Ctrl+C.");

            await new PrinterService(processor, feed, () => client.TokenNeedsRenewal, Console.Out).RunAsync(stop.Token);
            return 0;
        }
        catch (Exception e) when (e is InvalidOperationException or PrintServerException)
        {
            Console.Error.WriteLine(e.Message);
            return 1;
        }
    }

    /// <summary>"--ayar yol" verildiyse o; yoksa çalışılan klasörde, printer/ altında ve programın yanında aranır.</summary>
    private static string? FindSettingsFile(string[] args)
    {
        var index = Array.IndexOf(args, "--ayar");
        if (index >= 0 && index + 1 < args.Length)
        {
            return args[index + 1];
        }

        string[] candidates =
        [
            Path.Combine(Environment.CurrentDirectory, PrinterSettings.FileName),
            Path.Combine(Environment.CurrentDirectory, "printer", PrinterSettings.FileName),
            Path.Combine(AppContext.BaseDirectory, PrinterSettings.FileName),
        ];
        return candidates.FirstOrDefault(File.Exists);
    }

    /// <summary>
    /// Basılan iş listesi repo dışında durur (Windows'ta %LOCALAPPDATA%\Kroren); git'e girmez ve
    /// derleme klasörü silinince kaybolmaz.
    /// </summary>
    private static string PrintedJobsPath()
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kroren");
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, PrintedJobStore.DefaultFileName);
    }

    private static readonly PrintJob SampleJob = new(
        9001, PrintJobType.New, 42, 7, null, DateTimeOffset.Parse("2026-12-05T16:43:10Z"),
        [
            new("Mercimek Çorbası", 2, null, ["Limon"], []),
            new("Ayran", 1, null, [], []),
        ],
        "Çorbalar sıcak olsun.");
}
