using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using Kroren.Printer.Receipts;

namespace Kroren.Printer.Server;

/// <summary>Sonuç bildiriminin sunucudaki karşılığı (CONTRACT Bölüm 8.2).</summary>
public enum ReportOutcome
{
    /// <summary>200: sonuç kaydedildi ya da aynı sonuç daha önce kaydedilmişti.</summary>
    Accepted,

    /// <summary>409 PRINT_JOB_NOT_PENDING: iş artık Pending değil; yeniden basılmaz, yalnızca günlüğe yazılır.</summary>
    NotPending,
}

/// <summary>Fiş işleyicinin sunucudan istedikleri; testlerde sahte sunucuyla değiştirilir.</summary>
public interface IPrintServer
{
    Task<IReadOnlyList<PrintJob>> GetPendingJobsAsync(CancellationToken cancellationToken = default);

    Task<ReportOutcome> ReportResultAsync(int jobId, bool success, string? error, CancellationToken cancellationToken = default);
}

/// <summary>Sunucuya giriş yapılamadığında fırlatılır (ör. hatalı parola).</summary>
public sealed class PrintServerException(string message) : Exception(message);

/// <summary>
/// Fiş programının sunucuyla konuşan istemcisi (CONTRACT Bölüm 8 ve 8.3):
/// <c>yazici</c> kullanıcısıyla giriş, bekleyen işleri çekme ve sonucu bildirme.
/// Token süresi dolmadan en geç 10 dakika kala ya da sunucu 401 dönünce yeniden giriş yapar.
/// </summary>
public sealed class PrintServerClient : IPrintServer
{
    /// <summary>Token'ın bitmesine bu kadar süre kalınca yeniden giriş yapılır.</summary>
    public static readonly TimeSpan RenewBefore = TimeSpan.FromMinutes(10);

    private readonly HttpClient _http;
    private readonly PrinterSettings _settings;
    private readonly TimeProvider _time;
    private readonly SemaphoreSlim _loginLock = new(1, 1);
    private string? _token;
    private DateTimeOffset _expiresAt;

    public PrintServerClient(HttpClient http, PrinterSettings settings, TimeProvider time)
    {
        _http = http;
        _settings = settings;
        _time = time;
        _http.BaseAddress ??= new Uri(settings.ServerUrl);
    }

    /// <summary>
    /// Token yoksa ya da bitmesine 10 dakikadan az kaldıysa true. Fiş servisi buna bakıp
    /// SignalR bağlantısını yeni token'la yeniden kurar (CONTRACT 8.3).
    /// </summary>
    public bool TokenNeedsRenewal => _token is null || _time.GetUtcNow() >= _expiresAt - RenewBefore;

    /// <summary>Geçerli token'ı verir; gerekirse önce giriş yapar. SignalR bağlantısı da bunu kullanır.</summary>
    public async Task<string> GetTokenAsync(CancellationToken cancellationToken = default)
    {
        await _loginLock.WaitAsync(cancellationToken);
        try
        {
            if (TokenNeedsRenewal)
            {
                await LoginAsync(cancellationToken);
            }
            return _token!;
        }
        finally
        {
            _loginLock.Release();
        }
    }

    public async Task<IReadOnlyList<PrintJob>> GetPendingJobsAsync(CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(() => new HttpRequestMessage(HttpMethod.Get, "/api/print-jobs?status=Pending"), cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<PrintJob>>(PrintJobJson.Options, cancellationToken) ?? [];
    }

    public async Task<ReportOutcome> ReportResultAsync(int jobId, bool success, string? error, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(() => new HttpRequestMessage(HttpMethod.Post, $"/api/print-jobs/{jobId}/result")
        {
            Content = JsonContent.Create(new PrintResult(success, success ? null : error), options: PrintServerJson.Options),
        }, cancellationToken);

        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            return ReportOutcome.NotPending;
        }
        response.EnsureSuccessStatusCode();
        return ReportOutcome.Accepted;
    }

    /// <summary>İsteği token'la gönderir; 401 gelirse bir kez yeniden giriş yapıp tekrarlar.</summary>
    private async Task<HttpResponseMessage> SendAsync(Func<HttpRequestMessage> createRequest, CancellationToken cancellationToken)
    {
        var response = await SendWithTokenAsync(createRequest(), await GetTokenAsync(cancellationToken), cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized)
        {
            return response;
        }

        response.Dispose();
        _token = null; // süresi dolmuş say; GetTokenAsync yeniden giriş yapar
        return await SendWithTokenAsync(createRequest(), await GetTokenAsync(cancellationToken), cancellationToken);
    }

    private Task<HttpResponseMessage> SendWithTokenAsync(HttpRequestMessage request, string token, CancellationToken cancellationToken)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _http.SendAsync(request, cancellationToken);
    }

    private async Task LoginAsync(CancellationToken cancellationToken)
    {
        using var response = await _http.PostAsJsonAsync("/api/auth/login",
            new LoginRequest(_settings.Username, _settings.Password), PrintServerJson.Options, cancellationToken);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new PrintServerException($"Fiş programı sunucuya giriş yapamadı: '{_settings.Username}' için kullanıcı adı veya parola hatalı.");
        }
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(PrintServerJson.Options, cancellationToken)
            ?? throw new PrintServerException("Sunucunun giriş yanıtı boş geldi.");
        _token = body.AccessToken;
        _expiresAt = body.ExpiresAt;
    }

    private sealed record LoginRequest(string Username, string Password);

    private sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt);

    private sealed record PrintResult(bool Success, string? Error);
}

/// <summary>
/// İstek ve ayar JSON'u: camelCase, boş alanlar yazılmaz (<c>{ "success": true }</c>),
/// Türkçe harfler kaçış koduna çevrilmeden gider ("Yazıcıya", "Yaz\u0131c\u0131ya" değil).
/// </summary>
public static class PrintServerJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };
}
