using System.Net.Sockets;
using Kroren.Printer.Output;
using Kroren.Printer.Processing;
using Kroren.Printer.Receipts;
using Kroren.Printer.Server;

namespace Kroren.Printer.Tests;

/// <summary>
/// Fiş işleyici: bir kez basma, basılanları hatırlama ve sonucu bildirme (H6 AC2, CONTRACT Bölüm 8.2).
/// Sunucu ve yazıcı sahtedir; basılanlar listesi geçici bir dosyada tutulur.
/// </summary>
public sealed class PrintJobProcessorTests : IDisposable
{
    private readonly string _storePath = Path.Combine(Path.GetTempPath(), $"kroren-printed-{Guid.NewGuid():N}.txt");
    private readonly FakeServer _server = new();
    private readonly FakePrinter _printer = new();

    public void Dispose() => File.Delete(_storePath);

    private PrintJobProcessor CreateProcessor() =>
        new(_server, _printer, new PrintedJobStore(_storePath), new ReceiptFormatter(), TextWriter.Null);

    private static PrintJob Job(int id, string createdAt = "2026-12-05T16:43:10Z") =>
        new(id, PrintJobType.New, 42, 7, null, DateTimeOffset.Parse(createdAt), [new("Ayran", 1, null, [], [])], null);

    [Fact(DisplayName = "H6 AC1 · Gelen fiş basılır ve sunucuya başarı bildirilir")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC1"), Trait("Tur", "Birim")]
    public async Task Handle_NewJob_PrintsAndReportsSuccess()
    {
        // Verilen: Masa 7'nin 9001 numaralı fiş işi
        var processor = CreateProcessor();

        // Ne zaman: iş işlenir
        var outcome = await processor.HandleAsync(Job(9001));

        // O zaman: fiş metni yazıcıya gider ve sonuç başarılı bildirilir
        Assert.Equal(PrintOutcome.Printed, outcome);
        Assert.StartsWith("MASA 7\n", Assert.Single(_printer.Printed));
        Assert.Equal((9001, true, (string?)null), Assert.Single(_server.Reports));
    }

    [Fact(DisplayName = "H6 AC2 · Aynı fiş ikinci kez gelirse yeniden basılmaz")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC2"), Trait("Tur", "Birim")]
    public async Task Handle_SameJobTwice_PrintsOnce()
    {
        // Verilen: 9001 basılmış (ör. yeniden bağlanınca aynı iş tekrar geldi)
        var processor = CreateProcessor();
        await processor.HandleAsync(Job(9001));

        // Ne zaman: aynı iş yeniden gelir
        var outcome = await processor.HandleAsync(Job(9001));

        // O zaman: yazıcıya bir kez gitmiştir; ikinci seferde yalnızca sonuç bildirilir
        Assert.Equal(PrintOutcome.AlreadyPrinted, outcome);
        Assert.Single(_printer.Printed);
    }

    [Fact(DisplayName = "H6 AC2 · Program kapanıp açılınca basılmış fiş unutulmaz")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC2"), Trait("Tur", "Birim")]
    public async Task Handle_AfterRestart_RemembersPrintedJobs()
    {
        // Verilen: 9001 basıldı, sonra program kapandı
        await CreateProcessor().HandleAsync(Job(9001));

        // Ne zaman: program yeniden açılır (aynı dosyadan yeni işleyici) ve aynı iş gelir
        var outcome = await CreateProcessor().HandleAsync(Job(9001));

        // O zaman: fiş ikinci kez basılmaz
        Assert.Equal(PrintOutcome.AlreadyPrinted, outcome);
        Assert.Single(_printer.Printed);
    }

    [Fact(DisplayName = "H6 AC2 · Yazıcıya ulaşılamazsa fiş basılamadı olarak bildirilir")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC2"), Trait("Tur", "Birim")]
    public async Task Handle_PrinterUnreachable_ReportsFailure()
    {
        // Verilen: yazıcı kapalı
        _printer.FailNext(new SocketException((int)SocketError.ConnectionRefused));
        var processor = CreateProcessor();

        // Ne zaman: iş işlenir
        var outcome = await processor.HandleAsync(Job(9001));

        // O zaman: kasiyer ekranına gidecek hata metniyle başarısız bildirilir
        Assert.Equal(PrintOutcome.Failed, outcome);
        Assert.Equal((9001, false, "Yazıcıya bağlanılamadı, yazıcıyı kontrol edin"), Assert.Single(_server.Reports));
    }

    [Fact(DisplayName = "H6 AC2 · Basılamayan fiş kasiyer yeniden gönderince bu kez basılır")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC2"), Trait("Tur", "Birim")]
    public async Task Handle_RetryAfterFailure_PrintsOnce()
    {
        // Verilen: 9001 ilk denemede yazıcı kapalı olduğu için basılamadı
        _printer.FailNext(new SocketException((int)SocketError.ConnectionRefused));
        var processor = CreateProcessor();
        await processor.HandleAsync(Job(9001));

        // Ne zaman: kasiyer retry yapar, aynı iş (aynı id) yeniden gelir
        var outcome = await processor.HandleAsync(Job(9001));

        // O zaman: fiş bu kez basılır, bir kez basılmış olur
        Assert.Equal(PrintOutcome.Printed, outcome);
        Assert.Single(_printer.Printed);
        Assert.Equal((9001, true, (string?)null), _server.Reports[^1]);
    }

    [Fact(DisplayName = "H6 AC2 · Sonuç sunucuya ulaşmasa da basılan fiş ikinci kez basılmaz")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC2"), Trait("Tur", "Birim")]
    public async Task Handle_ReportLost_DoesNotPrintAgain()
    {
        // Verilen: fiş basıldı ama sonuç bildirimi ağ hatasıyla kayboldu (iş sunucuda Pending kaldı)
        _server.FailNextReport();
        var processor = CreateProcessor();
        var first = await processor.HandleAsync(Job(9001));

        // Ne zaman: iş açılışta bekleyenler arasında yeniden gelir
        var second = await processor.HandleAsync(Job(9001));

        // O zaman: hata programı durdurmaz; fiş tekrar basılmaz, yalnızca sonucu bildirilir
        Assert.Equal(PrintOutcome.Printed, first);
        Assert.Equal(PrintOutcome.AlreadyPrinted, second);
        Assert.Single(_printer.Printed);
        Assert.Equal((9001, true, (string?)null), Assert.Single(_server.Reports));
    }

    [Fact(DisplayName = "B8-2 · Açılışta bekleyen fişler oluşturulma sırasıyla basılır")]
    [Trait("Kural", "B8-2"), Trait("Tur", "Birim")]
    public async Task ProcessPending_PrintsInCreationOrder()
    {
        // Verilen: sunucuda sırası karışık gelen üç bekleyen iş
        _server.Pending.AddRange([
            Job(9003, "2026-12-05T16:45:00Z") with { TableNo = 3 },
            Job(9001, "2026-12-05T16:43:00Z") with { TableNo = 1 },
            Job(9002, "2026-12-05T16:44:00Z") with { TableNo = 2 },
        ]);

        // Ne zaman: bekleyen işler işlenir
        var count = await CreateProcessor().ProcessPendingAsync();

        // O zaman: en eski fiş önce basılır
        Assert.Equal(3, count);
        Assert.Equal(new[] { "MASA 1", "MASA 2", "MASA 3" }, _printer.Printed.Select(text => text.Split('\n')[0]));
    }

    [Fact(DisplayName = "H6 AC2 · Yazıcı 5 saniyede yanıt vermezse süre aşımı ayrı bir metinle bildirilir")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC2"), Trait("Tur", "Birim")]
    public void Describe_Timeout_ExplainsDelay()
    {
        // Verilen / Ne zaman: yazıcı süre sınırını aştı
        var text = PrintJobProcessor.Describe(new TaskCanceledException());

        // O zaman: kasiyer neden basılmadığını anlar
        Assert.Equal("Yazıcı 5 saniye içinde yanıt vermedi, yazıcıyı kontrol edin", text);
    }

    private sealed class FakePrinter : IReceiptOutput
    {
        private Exception? _nextError;

        public List<string> Printed { get; } = [];

        public void FailNext(Exception error) => _nextError = error;

        public Task PrintAsync(string receiptText, CancellationToken cancellationToken = default)
        {
            if (_nextError is { } error)
            {
                _nextError = null;
                throw error;
            }
            Printed.Add(receiptText);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeServer : IPrintServer
    {
        private bool _failNextReport;

        public List<PrintJob> Pending { get; } = [];

        /// <summary>Sunucuya ulaşan bildirimler (ulaşmayanlar listeye girmez).</summary>
        public List<(int JobId, bool Success, string? Error)> Reports { get; } = [];

        public void FailNextReport() => _failNextReport = true;

        public Task<IReadOnlyList<PrintJob>> GetPendingJobsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PrintJob>>(Pending);

        public Task<ReportOutcome> ReportResultAsync(int jobId, bool success, string? error, CancellationToken cancellationToken = default)
        {
            if (_failNextReport)
            {
                _failNextReport = false;
                throw new HttpRequestException("Sunucuya ulaşılamadı");
            }
            Reports.Add((jobId, success, error));
            return Task.FromResult(ReportOutcome.Accepted);
        }
    }
}
