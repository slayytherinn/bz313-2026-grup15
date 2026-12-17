using System.Net.Sockets;
using Kroren.Printer.Output;
using Kroren.Printer.Receipts;
using Kroren.Printer.Server;

namespace Kroren.Printer.Processing;

/// <summary>Bir fiş işinin işlenme sonucu.</summary>
public enum PrintOutcome
{
    Printed,
    AlreadyPrinted,
    Failed,
}

/// <summary>
/// Gelen fiş işini basar ve sonucu sunucuya bildirir (CONTRACT Bölüm 8.2, H6):
/// daha önce basıldıysa basmaz → basar → id'yi kaydeder → başarıyı bildirir.
/// Basılamazsa hata metniyle bildirir ve id'yi kaydetmez; kasiyer retry yapınca aynı iş yeniden basılır.
/// İşler sırayla işlenir: açılıştaki liste ile canlı bağlantıdan gelen aynı iş çakışmaz.
/// </summary>
public sealed class PrintJobProcessor(
    IPrintServer server,
    IReceiptOutput output,
    PrintedJobStore store,
    ReceiptFormatter formatter,
    TextWriter log)
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Program açılınca ya da yeniden bağlanınca bekleyen işleri oluşturulma sırasıyla işler.</summary>
    public async Task<int> ProcessPendingAsync(CancellationToken cancellationToken = default)
    {
        var jobs = await server.GetPendingJobsAsync(cancellationToken);
        foreach (var job in jobs.OrderBy(j => j.CreatedAt).ThenBy(j => j.Id))
        {
            await HandleAsync(job, cancellationToken);
        }
        return jobs.Count;
    }

    public async Task<PrintOutcome> HandleAsync(PrintJob job, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (store.Contains(job.Id))
            {
                // Daha önce basıldı; sonucu sunucuya ulaşmamış olabilir, yeniden bildirilir (sunucu 200 döner).
                await ReportAsync(job.Id, success: true, error: null, cancellationToken);
                return PrintOutcome.AlreadyPrinted;
            }

            try
            {
                await output.PrintAsync(formatter.Format(job), cancellationToken);
            }
            catch (Exception e) when (!cancellationToken.IsCancellationRequested)
            {
                var error = Describe(e);
                await log.WriteLineAsync($"Fiş {job.Id} basılamadı: {error} ({e.GetType().Name})");
                await ReportAsync(job.Id, success: false, error, cancellationToken);
                return PrintOutcome.Failed;
            }

            // Bildirimden önce kaydedilir: bildirim ağ hatasıyla kaybolsa bile fiş ikinci kez basılmaz.
            store.Add(job.Id);
            await ReportAsync(job.Id, success: true, error: null, cancellationToken);
            return PrintOutcome.Printed;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Kasiyer ekranındaki uyarıya giden hata metni (PrintJob.LastError).</summary>
    public static string Describe(Exception error) => error switch
    {
        SocketException => "Yazıcıya bağlanılamadı, yazıcıyı kontrol edin",
        OperationCanceledException => "Yazıcı 5 saniye içinde yanıt vermedi, yazıcıyı kontrol edin",
        IOException => "Yazıcıyla bağlantı koptu, yazıcıyı kontrol edin",
        _ => "Fiş basılamadı, yazıcıyı kontrol edin",
    };

    private async Task ReportAsync(int jobId, bool success, string? error, CancellationToken cancellationToken)
    {
        try
        {
            var outcome = await server.ReportResultAsync(jobId, success, error, cancellationToken);
            if (outcome == ReportOutcome.NotPending)
            {
                await log.WriteLineAsync($"Fiş {jobId}: sunucuda artık beklemede değil (PRINT_JOB_NOT_PENDING); yeniden basılmadı.");
            }
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            // İş sunucuda Pending kalır; açılışta ya da yeniden bağlanınca tekrar gelir ve yalnızca bildirilir.
            await log.WriteLineAsync($"Fiş {jobId} sonucu sunucuya bildirilemedi: {e.Message}");
        }
    }
}
