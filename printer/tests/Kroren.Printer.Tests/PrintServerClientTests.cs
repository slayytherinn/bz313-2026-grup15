using System.Net;
using System.Text;
using Kroren.Printer.Server;

namespace Kroren.Printer.Tests;

/// <summary>
/// Fiş programının sunucu istemcisi (CONTRACT Bölüm 8, 8.2, 8.3). Gerçek sunucu yerine istekleri
/// kaydeden ve hazır yanıt veren sahte bir sunucu kullanılır; zaman sabitlenir.
/// </summary>
public class PrintServerClientTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-05T16:00:00Z");
    private static readonly DateTimeOffset TokenExpiresAt = Now.AddHours(12);
    private static readonly PrinterSettings Settings = new("http://kroren.test", "yazici", "deneme-parola");

    private const string PendingJson = """
        [ { "id": 9001, "type": "New", "orderId": 42, "tableNo": 7, "previousTableNo": null,
            "createdAt": "2026-12-05T16:43:10Z",
            "lines": [ { "name": "Ayran", "quantity": 1, "previousQuantity": null, "removedIngredients": [], "bundleItems": [] } ],
            "note": null } ]
        """;

    private static (PrintServerClient Client, FakeServer Server, FakeTime Time) Create()
    {
        var server = new FakeServer();
        var time = new FakeTime(Now);
        return (new PrintServerClient(new HttpClient(server), Settings, time), server, time);
    }

    [Fact(DisplayName = "B8-3 · Program yazici kullanıcısıyla giriş yapar ve bekleyen işleri token'la çeker")]
    [Trait("Kural", "B8-3"), Trait("Tur", "Birim")]
    public async Task GetPendingJobs_LogsInAsPrinter_ThenSendsBearerToken()
    {
        // Verilen: sunucuda bekleyen bir fiş işi (9001)
        var (client, server, _) = Create();
        server.Respond("GET /api/print-jobs?status=Pending", HttpStatusCode.OK, PendingJson);

        // Ne zaman: bekleyen işler istenir
        var jobs = await client.GetPendingJobsAsync();

        // O zaman: önce yazici ile giriş yapılır, sonra istek token'la gider ve iş okunur
        Assert.Equal("POST /api/auth/login", server.Requests[0].Line);
        Assert.Equal("""{"username":"yazici","password":"deneme-parola"}""", server.Requests[0].Body);
        Assert.Equal("Bearer token-1", server.Requests[1].Authorization);
        Assert.Equal(9001, Assert.Single(jobs).Id);
    }

    [Theory(DisplayName = "B8-3 · Token bitmeden 10 dakika kala yeniden giriş yapılır, daha önce yapılmaz")]
    [Trait("Kural", "B8-3"), Trait("Tur", "Birim")]
    [InlineData(-601, 1)] // bitişe 10 dk 1 sn var: mevcut token kullanılır
    [InlineData(-600, 2)] // bitişe tam 10 dk var: yeniden giriş
    [InlineData(60, 2)]   // süresi dolmuş: yeniden giriş
    public async Task GetToken_RenewsTenMinutesBeforeExpiry(int secondsFromExpiry, int expectedLogins)
    {
        // Verilen: giriş yapılmış ve token'ı alınmış program
        var (client, server, time) = Create();
        await client.GetTokenAsync();

        // Ne zaman: saat token bitişine göre ilerler ve token yeniden istenir
        time.Now = TokenExpiresAt.AddSeconds(secondsFromExpiry);
        await client.GetTokenAsync();

        // O zaman: yalnızca 10 dakika sınırına gelinince yeniden giriş yapılır
        Assert.Equal(expectedLogins, server.Count("POST /api/auth/login"));
    }

    [Fact(DisplayName = "B8-3 · Servis, token'ın yenilenmesi gerektiğini 10 dakika sınırında anlar")]
    [Trait("Kural", "B8-3"), Trait("Tur", "Birim")]
    public async Task TokenNeedsRenewal_TurnsTrueTenMinutesBeforeExpiry()
    {
        // Verilen: giriş yapılmamış program; sonra giriş yapılır
        var (client, _, time) = Create();
        var beforeLogin = client.TokenNeedsRenewal;
        await client.GetTokenAsync();

        // Ne zaman: saat bitişe 10 dk 1 sn kalaya, sonra tam 10 dk kalaya gelir
        time.Now = TokenExpiresAt.AddSeconds(-601);
        var justBefore = client.TokenNeedsRenewal;
        time.Now = TokenExpiresAt.AddSeconds(-600);
        var atLimit = client.TokenNeedsRenewal;

        // O zaman: token yokken ve sınırda true, sınırdan önce false
        Assert.True(beforeLogin, "Giriş yokken yenileme gerekmeli");
        Assert.False(justBefore, "10 dk 1 sn kala yenileme gerekmemeli");
        Assert.True(atLimit, "Tam 10 dk kala yenileme gerekmeli");
    }

    [Fact(DisplayName = "B8-3 · Sunucu 401 dönerse yeniden giriş yapılır ve istek bir kez tekrarlanır")]
    [Trait("Kural", "B8-3"), Trait("Tur", "Birim")]
    public async Task Request_WhenUnauthorized_LogsInAgainAndRetriesOnce()
    {
        // Verilen: sunucu ilk isteği 401 ile geri çevirir (ör. sunucu yeniden başladı)
        var (client, server, _) = Create();
        server.Respond("GET /api/print-jobs?status=Pending", HttpStatusCode.Unauthorized, "");
        server.Respond("GET /api/print-jobs?status=Pending", HttpStatusCode.OK, PendingJson);

        // Ne zaman: bekleyen işler istenir
        var jobs = await client.GetPendingJobsAsync();

        // O zaman: ikinci giriş yapılır, istek yeni token'la tekrarlanır
        Assert.Equal(2, server.Count("POST /api/auth/login"));
        Assert.Equal("Bearer token-2", server.Requests[^1].Authorization);
        Assert.Single(jobs);
    }

    [Fact(DisplayName = "B8-3 · Parola hatalıysa anlaşılır bir hata verilir")]
    [Trait("Kural", "B8-3"), Trait("Tur", "Birim")]
    public async Task Login_WithWrongPassword_ThrowsClearError()
    {
        // Verilen: sunucu girişi 401 INVALID_CREDENTIALS ile reddeder
        var (client, server, _) = Create();
        server.Respond("POST /api/auth/login", HttpStatusCode.Unauthorized, """{"code":"INVALID_CREDENTIALS"}""");

        // Ne zaman: token istenir
        var error = await Assert.ThrowsAsync<PrintServerException>(() => client.GetTokenAsync());

        // O zaman: hata hangi kullanıcıyla giriş yapılamadığını söyler
        Assert.Contains("'yazici'", error.Message);
    }

    [Fact(DisplayName = "H6 AC1 · Basılan fiş sunucuya { success: true } olarak bildirilir")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC1"), Trait("Tur", "Birim")]
    public async Task ReportResult_Success_SendsSuccessTrue()
    {
        // Verilen: 9001 numaralı fiş basıldı
        var (client, server, _) = Create();

        // Ne zaman: sonuç bildirilir
        var outcome = await client.ReportResultAsync(9001, success: true, error: null);

        // O zaman: gövde yalnızca success alanını taşır
        Assert.Equal(ReportOutcome.Accepted, outcome);
        Assert.Equal("POST /api/print-jobs/9001/result", server.Requests[^1].Line);
        Assert.Equal("""{"success":true}""", server.Requests[^1].Body);
    }

    [Fact(DisplayName = "H6 AC2 · Basılamayan fiş hata metniyle sunucuya bildirilir")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC2"), Trait("Tur", "Birim")]
    public async Task ReportResult_Failure_SendsErrorText()
    {
        // Verilen: yazıcıya ulaşılamadı
        var (client, server, _) = Create();

        // Ne zaman: sonuç bildirilir
        await client.ReportResultAsync(9001, success: false, error: "Yazıcıya bağlanılamadı");

        // O zaman: gövde başarısızlığı ve nedenini taşır (kasiyer ekranında uyarı bundan çıkar)
        Assert.Equal("""{"success":false,"error":"Yazıcıya bağlanılamadı"}""", server.Requests[^1].Body);
    }

    [Fact(DisplayName = "B8-2 · 409 PRINT_JOB_NOT_PENDING hata sayılmaz, iş yeniden basılmasın diye bildirilir")]
    [Trait("Kural", "B8-2"), Trait("Tur", "Birim")]
    public async Task ReportResult_Conflict_ReturnsNotPending()
    {
        // Verilen: iş sunucuda artık Pending değil (ör. daha önce başka sonuç bildirildi)
        var (client, server, _) = Create();
        server.Respond("POST /api/print-jobs/9001/result", HttpStatusCode.Conflict, """{"code":"PRINT_JOB_NOT_PENDING"}""");

        // Ne zaman: sonuç bildirilir
        var outcome = await client.ReportResultAsync(9001, success: true, error: null);

        // O zaman: hata fırlatılmaz, sonuç NotPending olur
        Assert.Equal(ReportOutcome.NotPending, outcome);
    }

    [Fact(DisplayName = "B8-3 · Ayar dosyasında parola boşsa program anlaşılır bir hatayla durur")]
    [Trait("Kural", "B8-3"), Trait("Tur", "Birim")]
    public void LoadSettings_WithEmptyPassword_Throws()
    {
        // Verilen: parolası boş bırakılmış ayar dosyası
        var path = Path.Combine(Path.GetTempPath(), $"kroren-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """{ "serverUrl": "http://localhost:5000", "username": "yazici", "password": "" }""");

        try
        {
            // Ne zaman: ayarlar okunur
            var error = Assert.Throws<InvalidOperationException>(() => PrinterSettings.Load(path));

            // O zaman: hangi alanların dolu olması gerektiği söylenir
            Assert.Contains("password", error.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>Sabit saat: testler zamanı elle ilerletir (CONTRACT Bölüm 1, TimeProvider kuralı).</summary>
    private sealed class FakeTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>
    /// Sahte sunucu: gelen istekleri kaydeder. Girişte her seferinde yeni bir token verir (token-1, token-2…).
    /// Diğer istekler için sıradaki hazır yanıtı, yoksa 200 döner.
    /// </summary>
    private sealed class FakeServer : HttpMessageHandler
    {
        private readonly Dictionary<string, Queue<(HttpStatusCode Status, string Body)>> _responses = [];
        private int _logins;

        public List<(string Line, string? Authorization, string Body)> Requests { get; } = [];

        public void Respond(string line, HttpStatusCode status, string body)
        {
            if (!_responses.TryGetValue(line, out var queue))
            {
                _responses[line] = queue = new();
            }
            queue.Enqueue((status, body));
        }

        public int Count(string line) => Requests.Count(r => r.Line == line);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var line = $"{request.Method} {request.RequestUri!.PathAndQuery}";
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((line, request.Headers.Authorization?.ToString(), body));

            if (_responses.TryGetValue(line, out var queue) && queue.Count > 0)
            {
                var (status, responseBody) = queue.Dequeue();
                return new HttpResponseMessage(status) { Content = new StringContent(responseBody, Encoding.UTF8, "application/json") };
            }

            if (line == "POST /api/auth/login")
            {
                _logins++;
                var token = $$"""{"accessToken":"token-{{_logins}}","expiresAt":"{{TokenExpiresAt:O}}"}""";
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(token, Encoding.UTF8, "application/json") };
            }

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("", Encoding.UTF8, "application/json") };
        }
    }
}
