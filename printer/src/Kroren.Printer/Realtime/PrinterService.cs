using Kroren.Printer.Processing;
using Kroren.Printer.Receipts;
using Kroren.Printer.Server;

namespace Kroren.Printer.Realtime;

/// <summary>
/// Fiş programının çalışma döngüsü (CONTRACT Bölüm 8.2, 8.3):
/// bağlan → bekleyen işleri bas → canlı gelen işleri bas. Bağlantı geri gelince arada kaçan işler,
/// bekleyenler listesinden basılır. Token yenilenmesi gerekince bağlantı yeni token'la yeniden kurulur.
/// Sunucuya ulaşılamazsa 5 sn arayla yeniden dener; parola hatalıysa denemeyi bırakır.
/// </summary>
public sealed class PrinterService(
    PrintJobProcessor processor,
    IPrintJobFeed feed,
    Func<bool> tokenNeedsRenewal,
    TextWriter log,
    Func<TimeSpan, CancellationToken, Task>? delay = null)
{
    public static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan TokenCheckInterval = TimeSpan.FromMinutes(1);

    private readonly Func<TimeSpan, CancellationToken, Task> _delay = delay ?? Task.Delay;

    /// <summary>İptal edilene kadar (Ctrl+C) çalışır. Parola hatalıysa <see cref="PrintServerException"/> fırlatır.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            await ConnectAsync(cancellationToken);
            while (true)
            {
                await _delay(TokenCheckInterval, cancellationToken);
                if (tokenNeedsRenewal())
                {
                    await log.WriteLineAsync("Token yenileniyor; canlı bağlantı yeni token'la yeniden kuruluyor.");
                    await feed.StopAsync(cancellationToken);
                    await ConnectAsync(cancellationToken);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await log.WriteLineAsync("Fiş programı durduruluyor.");
        }
        finally
        {
            await feed.StopAsync(CancellationToken.None);
        }
    }

    private async Task ConnectAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            try
            {
                await feed.StartAsync(OnJobAsync, CatchUpAsync, cancellationToken);
                await log.WriteLineAsync("Sunucuya bağlandı; fişler bekleniyor.");
                break;
            }
            catch (Exception e) when (e is not PrintServerException && !cancellationToken.IsCancellationRequested)
            {
                await log.WriteLineAsync($"Sunucuya bağlanılamadı ({e.Message}); {RetryDelay.TotalSeconds:0} sn sonra yeniden denenecek.");
                await _delay(RetryDelay, cancellationToken);
            }
        }

        // Program kapalıyken ya da bağlantı yokken oluşan işler kaybolmasın.
        await CatchUpAsync();
    }

    private async Task OnJobAsync(PrintJob job)
    {
        try
        {
            await processor.HandleAsync(job);
        }
        catch (Exception e)
        {
            await log.WriteLineAsync($"Fiş {job.Id} işlenemedi: {e.Message}");
        }
    }

    private async Task CatchUpAsync()
    {
        try
        {
            var count = await processor.ProcessPendingAsync();
            if (count > 0)
            {
                await log.WriteLineAsync($"Bekleyen {count} fiş işlendi.");
            }
        }
        catch (Exception e)
        {
            // Bekleyenler bir sonraki bağlanmada yeniden istenir.
            await log.WriteLineAsync($"Bekleyen fişler alınamadı: {e.Message}");
        }
    }
}
