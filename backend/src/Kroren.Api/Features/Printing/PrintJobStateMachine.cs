using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Features.Printing;

/// <summary>
/// Fiş işi durum geçiş makinesi.
/// CONTRACT.md Bölüm 8.2 tablosunun veritabanından bağımsız saf mantık karşılığı.
/// Sahibi: D · Haberleşme ve donanım
/// </summary>
public static class PrintJobStateMachine
{
    /// <summary>
    /// Sonuç bildirimini (success/failure) işler; yeni durumu ve yan etkileri döner.
    /// CONTRACT.md Bölüm 8.2 — POST /api/print-jobs/{id}/result
    /// </summary>
    public static PrintJobTransitionResult ApplyResult(
        PrintJobStatus currentStatus,
        bool success,
        string? errorMessage,
        TimeProvider timeProvider)
    {
        // Aynı sonuç ikinci kez gelirse (ağ hatası): hiçbir şey değişmez, olay yayınlanmaz.
        if (currentStatus == PrintJobStatus.Printed && success)
            return PrintJobTransitionResult.NoChange(statusCode: 200);

        if (currentStatus == PrintJobStatus.Failed && !success)
            return PrintJobTransitionResult.NoChange(statusCode: 200);

        // Mevcut durumla çelişen sonuç: Printed + başarısız veya Failed + başarılı
        if (currentStatus != PrintJobStatus.Pending)
            return PrintJobTransitionResult.Conflict("PRINT_JOB_NOT_PENDING");

        // İş Pending, success: true → Printed
        if (success)
        {
            return new PrintJobTransitionResult
            {
                NewStatus = PrintJobStatus.Printed,
                PrintedAt = timeProvider.GetUtcNow(),
                IncrementAttempts = true,
                PublishStatusChanged = true,
                StatusCode = 200,
            };
        }

        // İş Pending, success: false → Failed
        return new PrintJobTransitionResult
        {
            NewStatus = PrintJobStatus.Failed,
            LastError = errorMessage,
            IncrementAttempts = true,
            PublishStatusChanged = true,
            StatusCode = 200,
        };
    }

    /// <summary>
    /// Yeniden basma isteğini işler.
    /// CONTRACT.md Bölüm 8.2 — POST /api/print-jobs/{id}/retry
    /// </summary>
    public static PrintJobTransitionResult ApplyRetry(PrintJobStatus currentStatus)
    {
        // Yalnızca Failed durumundaki iş yeniden gönderilebilir.
        if (currentStatus != PrintJobStatus.Failed)
            return PrintJobTransitionResult.Conflict("PRINT_JOB_NOT_FAILED");

        // Failed → Pending; Attempts değişmez, LastError korunur.
        return new PrintJobTransitionResult
        {
            NewStatus = PrintJobStatus.Pending,
            IncrementAttempts = false,
            KeepLastError = true,
            PublishStatusChanged = true,
            PublishJobCreated = true,
            StatusCode = 200,
        };
    }
}

/// <summary>
/// PrintJobStateMachine'den dönen geçiş sonucu.
/// </summary>
public sealed class PrintJobTransitionResult
{
    /// <summary>Yeni durum; <c>null</c> ise hiçbir şey değişmez.</summary>
    public PrintJobStatus? NewStatus { get; init; }

    /// <summary>Attempts alanı 1 artırılsın mı?</summary>
    public bool IncrementAttempts { get; init; }

    /// <summary>LastError mevcut değeri korunsun mu? (retry'da kullanılır)</summary>
    public bool KeepLastError { get; init; }

    /// <summary>
    /// PrintedAt değeri; yalnızca Printed geçişinde dolu gelir.
    /// PrintJob.PrintedAt (DateTimeOffset?) ile uyumlu.
    /// </summary>
    public DateTimeOffset? PrintedAt { get; init; }

    /// <summary>Yeni LastError değeri; yalnızca Failed geçişinde dolu gelir.</summary>
    public string? LastError { get; init; }

    /// <summary>PrintJobStatusChanged olayı yayınlansın mı?</summary>
    public bool PublishStatusChanged { get; init; }

    /// <summary>PrintJobCreated olayı yayınlansın mı? (retry'da aynı iş yeniden gönderilir)</summary>
    public bool PublishJobCreated { get; init; }

    /// <summary>HTTP yanıt kodu.</summary>
    public int StatusCode { get; init; }

    /// <summary>409 çakışma hata kodu; <c>null</c> ise hata yok.</summary>
    public string? ConflictCode { get; init; }

    /// <summary>Çakışma var mı?</summary>
    public bool IsConflict => ConflictCode is not null;

    /// <summary>Hiçbir şey değişmez (idempotent sonuç), olay yayınlanmaz.</summary>
    public bool IsNoChange => NewStatus is null && !IsConflict;

    internal static PrintJobTransitionResult NoChange(int statusCode) =>
        new() { StatusCode = statusCode };

    internal static PrintJobTransitionResult Conflict(string code) =>
        new() { ConflictCode = code, StatusCode = 409 };
}
