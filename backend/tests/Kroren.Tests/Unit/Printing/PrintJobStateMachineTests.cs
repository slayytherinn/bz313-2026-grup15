using Kroren.Api.Features.Printing;
using Kroren.Api.Shared.Contract;

namespace Kroren.Tests.Unit.Printing;

/// <summary>
/// CONTRACT.md Bölüm 8.2 durum geçiş tablosunun birim testleri.
/// Her tablo satırı en az bir test metoduyla doğrulanır.
/// </summary>
public class PrintJobStateMachineTests
{
    // Sabit zaman: CONTRACT.md Bölüm 9 örnek verisinin tarihi
    private static readonly DateTimeOffset FixedNow =
        new(2026, 12, 8, 13, 0, 0, TimeSpan.Zero);

    private readonly TimeProvider _time = new FixedTimeProvider(FixedNow);

    // ─── ApplyResult: Satır 1 ───────────────────────────────────────────────

    [Fact(DisplayName = "H6 AC2 · Pending + success:true → Printed, PrintedAt yazılır, Attempts artar, olay yayınlanır")]
    [Trait("Hikaye", "H6")]
    [Trait("Kural", "B8-2")]
    public void ApplyResult_WhenPendingAndSuccess_ReturnsPrinted()
    {
        // Verilen
        var current = PrintJobStatus.Pending;

        // Ne zaman
        var result = PrintJobStateMachine.ApplyResult(current, success: true, errorMessage: null, _time);

        // O zaman
        Assert.Equal(PrintJobStatus.Printed, result.NewStatus);
        Assert.Equal(FixedNow, result.PrintedAt);
        Assert.True(result.IncrementAttempts);
        Assert.True(result.PublishStatusChanged);
        Assert.Equal(200, result.StatusCode);
        Assert.False(result.IsConflict);
    }

    // ─── ApplyResult: Satır 2 ───────────────────────────────────────────────

    [Fact(DisplayName = "H6 AC2 · Pending + success:false → Failed, LastError yazılır, Attempts artar, olay yayınlanır")]
    [Trait("Hikaye", "H6")]
    [Trait("Kural", "B8-2")]
    public void ApplyResult_WhenPendingAndFailure_ReturnsFailed()
    {
        // Verilen
        var current = PrintJobStatus.Pending;
        const string error = "Kağıt bitti";

        // Ne zaman
        var result = PrintJobStateMachine.ApplyResult(current, success: false, errorMessage: error, _time);

        // O zaman
        Assert.Equal(PrintJobStatus.Failed, result.NewStatus);
        Assert.Equal(error, result.LastError);
        Assert.True(result.IncrementAttempts);
        Assert.True(result.PublishStatusChanged);
        Assert.Equal(200, result.StatusCode);
        Assert.False(result.IsConflict);
    }

    // ─── ApplyResult: Satır 3a — idempotent başarılı ────────────────────────

    [Fact(DisplayName = "H6 AC2 · Printed + success:true (aynı sonuç tekrar) → hiçbir şey değişmez, 200")]
    [Trait("Hikaye", "H6")]
    [Trait("Kural", "B8-2")]
    public void ApplyResult_WhenAlreadyPrintedAndSuccess_ReturnsNoChange()
    {
        // Verilen
        var current = PrintJobStatus.Printed;

        // Ne zaman
        var result = PrintJobStateMachine.ApplyResult(current, success: true, errorMessage: null, _time);

        // O zaman
        Assert.True(result.IsNoChange);
        Assert.Equal(200, result.StatusCode);
        Assert.False(result.PublishStatusChanged);
    }

    // ─── ApplyResult: Satır 3b — idempotent başarısız ───────────────────────

    [Fact(DisplayName = "H6 AC2 · Failed + success:false (aynı sonuç tekrar) → hiçbir şey değişmez, 200")]
    [Trait("Hikaye", "H6")]
    [Trait("Kural", "B8-2")]
    public void ApplyResult_WhenAlreadyFailedAndFailure_ReturnsNoChange()
    {
        // Verilen
        var current = PrintJobStatus.Failed;

        // Ne zaman
        var result = PrintJobStateMachine.ApplyResult(current, success: false, errorMessage: "bağlantı hatası", _time);

        // O zaman
        Assert.True(result.IsNoChange);
        Assert.Equal(200, result.StatusCode);
        Assert.False(result.PublishStatusChanged);
    }

    // ─── ApplyResult: Satır 4a — çelişen sonuç (Printed + başarısız) ────────

    [Fact(DisplayName = "H6 AC2 · Printed + success:false → 409 PRINT_JOB_NOT_PENDING")]
    [Trait("Hikaye", "H6")]
    [Trait("Kural", "B8-2")]
    public void ApplyResult_WhenPrintedAndFailure_ReturnsConflict()
    {
        // Verilen
        var current = PrintJobStatus.Printed;

        // Ne zaman
        var result = PrintJobStateMachine.ApplyResult(current, success: false, errorMessage: "hata", _time);

        // O zaman
        Assert.True(result.IsConflict);
        Assert.Equal("PRINT_JOB_NOT_PENDING", result.ConflictCode);
        Assert.Equal(409, result.StatusCode);
    }

    // ─── ApplyResult: Satır 4b — çelişen sonuç (Failed + başarılı) ──────────

    [Fact(DisplayName = "H6 AC2 · Failed + success:true → 409 PRINT_JOB_NOT_PENDING")]
    [Trait("Hikaye", "H6")]
    [Trait("Kural", "B8-2")]
    public void ApplyResult_WhenFailedAndSuccess_ReturnsConflict()
    {
        // Verilen
        var current = PrintJobStatus.Failed;

        // Ne zaman
        var result = PrintJobStateMachine.ApplyResult(current, success: true, errorMessage: null, _time);

        // O zaman
        Assert.True(result.IsConflict);
        Assert.Equal("PRINT_JOB_NOT_PENDING", result.ConflictCode);
        Assert.Equal(409, result.StatusCode);
    }

    // ─── ApplyRetry: Satır 5 — başarılı retry ───────────────────────────────

    [Fact(DisplayName = "H6 AC3 · Failed + retry → Pending, Attempts değişmez, LastError korunur, iki olay yayınlanır")]
    [Trait("Hikaye", "H6")]
    [Trait("Kural", "B8-2")]
    public void ApplyRetry_WhenFailed_ReturnsPending()
    {
        // Verilen
        var current = PrintJobStatus.Failed;

        // Ne zaman
        var result = PrintJobStateMachine.ApplyRetry(current);

        // O zaman
        Assert.Equal(PrintJobStatus.Pending, result.NewStatus);
        Assert.False(result.IncrementAttempts);   // Attempts değişmez
        Assert.True(result.KeepLastError);         // LastError korunur
        Assert.True(result.PublishStatusChanged);  // PrintJobStatusChanged yayınlanır
        Assert.True(result.PublishJobCreated);     // PrintJobCreated yeniden yayınlanır
        Assert.Equal(200, result.StatusCode);
        Assert.False(result.IsConflict);
    }

    // ─── ApplyRetry: Satır 6 — geçersiz retry (Pending) ─────────────────────

    [Fact(DisplayName = "H6 AC3 · Pending + retry → 409 PRINT_JOB_NOT_FAILED")]
    [Trait("Hikaye", "H6")]
    [Trait("Kural", "B8-2")]
    public void ApplyRetry_WhenPending_ReturnsConflict()
    {
        // Verilen
        var current = PrintJobStatus.Pending;

        // Ne zaman
        var result = PrintJobStateMachine.ApplyRetry(current);

        // O zaman
        Assert.True(result.IsConflict);
        Assert.Equal("PRINT_JOB_NOT_FAILED", result.ConflictCode);
        Assert.Equal(409, result.StatusCode);
    }

    // ─── ApplyRetry: Satır 6 — geçersiz retry (Printed) ─────────────────────

    [Fact(DisplayName = "H6 AC3 · Printed + retry → 409 PRINT_JOB_NOT_FAILED")]
    [Trait("Hikaye", "H6")]
    [Trait("Kural", "B8-2")]
    public void ApplyRetry_WhenPrinted_ReturnsConflict()
    {
        // Verilen
        var current = PrintJobStatus.Printed;

        // Ne zaman
        var result = PrintJobStateMachine.ApplyRetry(current);

        // O zaman
        Assert.True(result.IsConflict);
        Assert.Equal("PRINT_JOB_NOT_FAILED", result.ConflictCode);
        Assert.Equal(409, result.StatusCode);
    }

    // ─── Sınır durumu: hata mesajı null olabilir ─────────────────────────────

    [Fact(DisplayName = "H6 AC2 · Pending + success:false + null error → LastError null olarak yazılır")]
    [Trait("Hikaye", "H6")]
    [Trait("Kural", "B8-2")]
    public void ApplyResult_WhenFailureWithNullError_LastErrorIsNull()
    {
        // Verilen
        var current = PrintJobStatus.Pending;

        // Ne zaman
        var result = PrintJobStateMachine.ApplyResult(current, success: false, errorMessage: null, _time);

        // O zaman
        Assert.Equal(PrintJobStatus.Failed, result.NewStatus);
        Assert.Null(result.LastError);
    }
}

/// <summary>Test için sabit zaman sağlayıcısı.</summary>
internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
