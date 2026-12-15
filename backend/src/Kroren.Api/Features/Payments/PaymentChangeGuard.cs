using System.Security.Claims;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Common;
using Kroren.Api.Shared.Contract;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Payments;

/// <summary>
/// Ödeme iptali ve düzeltmesinin ortak denetimleri (CONTRACT Bölüm 4, madde 36, 38, 45).
/// </summary>
public static class PaymentChangeGuard
{
    /// <summary>Yönetici kendisi onaylar; kasiyer için PIN'i eşleşen aktif yönetici. Eşleşme yoksa null.</summary>
    public static async Task<int?> ResolveApproverAsync(
        ClaimsPrincipal user, int staffId, string? approvalPin, AppDbContext db, IPasswordHasher<Staff> hasher, CancellationToken ct) =>
        user.IsInRole(nameof(StaffRole.Manager))
            ? staffId
            : await ApprovalPins.FindApproverAsync(db, hasher, approvalPin, ct);

    public static IResult InvalidPin() =>
        ApiProblems.Create(403, ErrorCodes.InvalidApprovalPin, "Yönetici onay PIN'i hatalı.");

    /// <summary>Ödeme iptal edilmiş mi, kendi iş gününde mi, gün kapatılmış mı. Sorun yoksa null.</summary>
    public static async Task<IResult?> CheckAsync(AppDbContext db, Payment payment, DateTimeOffset now, CancellationToken ct)
    {
        if (payment.CancelledAt is not null)
            return ApiProblems.Create(409, ErrorCodes.PaymentAlreadyCancelled, "Ödeme zaten iptal edilmiş.");
        if (PaymentCancelRules.CheckBusinessDay(payment.RecordedAt, now) is not null)
            return ApiProblems.Create(409, ErrorCodes.PaymentOutsideBusinessDay,
                "Ödeme yalnızca kaydedildiği iş günü içinde değiştirilebilir.");
        var day = BusinessDay.Of(payment.RecordedAt);
        if (await db.DailyReports.AnyAsync(r => r.BusinessDate == day, ct))
            return ApiProblems.Create(409, ErrorCodes.BusinessDayClosed, "Bu iş günü kapatıldı; ödemeleri değiştirilemez.");
        return null;
    }
}
