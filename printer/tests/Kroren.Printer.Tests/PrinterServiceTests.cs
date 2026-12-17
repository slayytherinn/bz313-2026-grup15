using Kroren.Printer.Output;
using Kroren.Printer.Processing;
using Kroren.Printer.Realtime;
using Kroren.Printer.Receipts;
using Kroren.Printer.Server;

namespace Kroren.Printer.Tests;

/// <summary>
/// Fiş programının çalışma döngüsü (CONTRACT Bölüm 7, 8.2, 8.3). Canlı bağlantı, sunucu ve yazıcı sahtedir.
/// Bekleme süreleri gerçekten beklenmez: her beklemede <see cref="OnWait"/> çağrılır; test o anda
/// olay üretir ve istediği beklemede servisi durdurur.
/// </summary>
public sealed class PrinterServiceTests : IDisposable
{
    private readonly string _storePath = Path.Combine(Path.GetTempPath(), $"kroren-service-{Guid.NewGuid():N}.txt");
    private readonly FakeServer _server = new();
    private readonly FakePrinter _printer = new();
    private readonly FakeFeed _feed = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly List<TimeSpan> _waits = [];
    private bool _tokenNeedsRenewal;

    /// <summary>Her beklemede çağrılır; parametre kaçıncı bekleme olduğudur (1'den başlar).</summary>
    private Action<int> OnWait { get; set; } = _ => { };

    public void Dispose()
    {
        _stop.Dispose();
        File.Delete(_storePath);
    }

    private Task RunAsync()
    {
        var processor = new PrintJobProcessor(_server, _printer, new PrintedJobStore(_storePath), new ReceiptFormatter(), TextWriter.Null);
        var service = new PrinterService(processor, _feed, () => _tokenNeedsRenewal, TextWriter.Null, (wait, token) =>
        {
            _waits.Add(wait);
            OnWait(_waits.Count);
            token.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        });
        return service.RunAsync(_stop.Token);
    }

    private static PrintJob Job(int id, int table = 7) =>
        new(id, PrintJobType.New, 42, table, null, DateTimeOffset.Parse("2026-12-05T16:43:10Z"), [new("Ayran", 1, null, [], [])], null);

    [Fact(DisplayName = "B8-2 · Program açılınca bağlanır ve kapalıyken biriken fişleri basar")]
    [Trait("Kural", "B8-2"), Trait("Tur", "Birim")]
    public async Task Run_OnStart_ConnectsThenPrintsPendingJobs()
    {
        // Verilen: program kapalıyken Masa 3 için bir fiş oluşmuş
        _server.Pending.Add(Job(9001, table: 3));
        OnWait = _ => _stop.Cancel();

        // Ne zaman: program çalışır
        await RunAsync();

        // O zaman: bağlantı kurulur ve bekleyen fiş basılır; durunca bağlantı kapatılır
        Assert.Equal(1, _feed.StartCount);
        Assert.StartsWith("MASA 3\n", Assert.Single(_printer.Printed));
        Assert.True(_feed.StopCount >= 1, "Bağlantı kapatılmadı");
    }

    [Fact(DisplayName = "H6 AC1 · Canlı bağlantıdan gelen fiş hemen basılır")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC1"), Trait("Tur", "Birim")]
    public async Task Run_WhenJobArrives_PrintsIt()
    {
        // Verilen: program çalışıyor, bekleyen fiş yok
        OnWait = _ =>
        {
            // Ne zaman: kasiyer siparişi onaylar, sunucu PrintJobCreated gönderir
            _feed.PushAsync(Job(9001)).GetAwaiter().GetResult();
            _stop.Cancel();
        };

        await RunAsync();

        // O zaman: fiş basılır ve sunucuya başarı bildirilir
        Assert.Single(_printer.Printed);
        Assert.Equal((9001, true), Assert.Single(_server.Reports));
    }

    [Fact(DisplayName = "B8-2 · Bağlantı geri gelince arada kaçan fişler basılır")]
    [Trait("Kural", "B8-2"), Trait("Tur", "Birim")]
    public async Task Run_WhenReconnected_PrintsJobsMissedWhileDisconnected()
    {
        // Verilen: bağlantı koptu ve bu sırada 9002 oluştu (olay programa ulaşmadı)
        OnWait = _ =>
        {
            _server.Pending.Add(Job(9002));

            // Ne zaman: bağlantı kendiliğinden geri gelir
            _feed.ReconnectAsync().GetAwaiter().GetResult();
            _stop.Cancel();
        };

        await RunAsync();

        // O zaman: kaçan fiş bekleyenler listesinden alınıp basılır
        Assert.Single(_printer.Printed);
    }

    [Fact(DisplayName = "B8-3 · Token yenilenmesi gerekince bağlantı yeni token'la yeniden kurulur")]
    [Trait("Kural", "B8-3"), Trait("Tur", "Birim")]
    public async Task Run_WhenTokenNeedsRenewal_RestartsConnection()
    {
        // Verilen: program bağlı; ilk kontrolde token'ın bitmesine 10 dakikadan az kalmış
        _tokenNeedsRenewal = true;
        OnWait = n =>
        {
            if (n == 2)
            {
                _stop.Cancel();
            }
        };

        // Ne zaman: program dakikalık token kontrolünü yapar
        await RunAsync();

        // O zaman: bağlantı kapatılıp yeniden kurulur (yeni bağlantı yeni token'ı ister)
        Assert.Equal(2, _feed.StartCount);
        Assert.Equal(new[] { PrinterService.TokenCheckInterval, PrinterService.TokenCheckInterval }, _waits);
    }

    [Fact(DisplayName = "B8-3 · Sunucuya ulaşılamazsa 5 saniye arayla yeniden bağlanmayı dener")]
    [Trait("Kural", "B8-3"), Trait("Tur", "Birim")]
    public async Task Run_WhenServerUnreachable_RetriesEveryFiveSeconds()
    {
        // Verilen: sunucu ilk iki denemede kapalı
        _feed.FailNextStarts(2, () => new HttpRequestException("Bağlantı reddedildi"));
        OnWait = n =>
        {
            if (n == 3)
            {
                _stop.Cancel();
            }
        };

        // Ne zaman: program çalışır
        await RunAsync();

        // O zaman: 5 sn arayla iki kez daha denenir ve üçüncüde bağlanılır
        Assert.Equal(3, _feed.StartCount);
        Assert.Equal(new[] { PrinterService.RetryDelay, PrinterService.RetryDelay, PrinterService.TokenCheckInterval }, _waits);
    }

    [Fact(DisplayName = "B8-3 · Parola hatalıysa yeniden denemez, hatayla durur")]
    [Trait("Kural", "B8-3"), Trait("Tur", "Birim")]
    public async Task Run_WhenPasswordWrong_StopsWithError()
    {
        // Verilen: ayar dosyasındaki parola hatalı
        _feed.FailNextStarts(1, () => new PrintServerException("Fiş programı sunucuya giriş yapamadı"));

        // Ne zaman: program çalışır
        var error = await Record.ExceptionAsync(RunAsync);

        // O zaman: sonsuza kadar denemez; hata programı durdurur
        Assert.IsType<PrintServerException>(error);
        Assert.Equal(1, _feed.StartCount);
        Assert.Empty(_waits);
    }

    private sealed class FakeFeed : IPrintJobFeed
    {
        private Func<PrintJob, Task>? _onJob;
        private Func<Task>? _onReconnected;
        private int _failuresLeft;
        private Func<Exception>? _failure;

        public int StartCount { get; private set; }

        public int StopCount { get; private set; }

        public void FailNextStarts(int count, Func<Exception> failure) => (_failuresLeft, _failure) = (count, failure);

        public Task StartAsync(Func<PrintJob, Task> onJob, Func<Task> onReconnected, CancellationToken cancellationToken)
        {
            StartCount++;
            if (_failuresLeft > 0)
            {
                _failuresLeft--;
                throw _failure!();
            }
            (_onJob, _onReconnected) = (onJob, onReconnected);
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            StopCount++;
            return Task.CompletedTask;
        }

        public Task PushAsync(PrintJob job) => _onJob!(job);

        public Task ReconnectAsync() => _onReconnected!();
    }

    private sealed class FakePrinter : IReceiptOutput
    {
        public List<string> Printed { get; } = [];

        public Task PrintAsync(string receiptText, CancellationToken cancellationToken = default)
        {
            Printed.Add(receiptText);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeServer : IPrintServer
    {
        public List<PrintJob> Pending { get; } = [];

        public List<(int JobId, bool Success)> Reports { get; } = [];

        public Task<IReadOnlyList<PrintJob>> GetPendingJobsAsync(CancellationToken cancellationToken = default)
        {
            // Sunucu gibi: istenen anda bekleyenlerin kopyası döner, sonra liste boşalır.
            IReadOnlyList<PrintJob> jobs = [.. Pending];
            Pending.Clear();
            return Task.FromResult(jobs);
        }

        public Task<ReportOutcome> ReportResultAsync(int jobId, bool success, string? error, CancellationToken cancellationToken = default)
        {
            Reports.Add((jobId, success));
            return Task.FromResult(ReportOutcome.Accepted);
        }
    }
}
