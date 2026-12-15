using System.Security.Claims;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Common;
using Kroren.Api.Features.Orders;
using Kroren.Api.Shared.Contract;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Kroren.Api.Features.Payments;

/// <summary>POST /api/payments/{id}/cancel isteği. Yönetici approvalPin göndermez.</summary>
public record CancelPaymentRequest(string? Reason, string? ApprovalPin);

public record CancelPaymentResponse(PaymentDto Payment, BillDto Bill);

/// <summary>
/// Ödeme iptali. CONTRACT Bölüm 4 (madde 36, 38, 39), Bölüm 5.3.
/// Ödeme silinmez; iptal alanları yazılır. Kapalı adisyonun ödemesi iptal edilirse adisyon yeniden açılır.
/// </summary>
public static class PaymentCancelEndpoint
{
    public static async Task<IResult> CancelAsync(
        int id,
        CancelPaymentRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        TimeProvider time,
        IPasswordHasher<Staff> hasher,
        IRestaurantNotifier notifier,
        ILoggerFactory loggers,
        CancellationToken ct)
    {
        // 1) Neden zorunlu (3–200 karakter).
        if (OrderRules.CheckReason(request.Reason) is not null)
            return ApiProblems.Create(400, ErrorCodes.ValidationFailed, "İptal nedeni 3–200 karakter olmalı.");
        var reason = request.Reason!.Trim();

        // 2) Yönetici doğrudan iptal eder; kasiyer yönetici onay PIN'i girer (madde 38).
        var staffId = int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
        int approverId;
        if (user.IsInRole(nameof(StaffRole.Manager)))
            approverId = staffId;
        else if (await ApprovalPins.FindApproverAsync(db, hasher, request.ApprovalPin, ct) is { } managerId)
            approverId = managerId;
        else
            return ApiProblems.Create(403, ErrorCodes.InvalidApprovalPin, "Yönetici onay PIN'i hatalı.");

        var billId = await db.Payments.Where(p => p.Id == id).Select(p => (int?)p.BillId).FirstOrDefaultAsync(ct);
        if (billId is null)
            return ApiProblems.Create(404, ErrorCodes.NotFound, "Ödeme bulunamadı.");

        var now = time.GetUtcNow();
        Payment payment;
        Bill bill;
        int tableNo;
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            // 3) Adisyon kilitlenir: aynı ödemeye aynı anda gelen iki iptalden ikincisi birincinin bitmesini bekler.
            bill = await db.Bills.FromSql($"SELECT * FROM bills WHERE id = {billId} FOR UPDATE").SingleAsync(ct);
            payment = await db.Payments.SingleAsync(p => p.Id == id, ct);

            // 4) Kurallar (madde 36, 45).
            if (payment.CancelledAt is not null)
                return ApiProblems.Create(409, ErrorCodes.PaymentAlreadyCancelled, "Ödeme zaten iptal edilmiş.");
            if (PaymentCancelRules.CheckBusinessDay(payment.RecordedAt, now) is not null)
                return ApiProblems.Create(409, ErrorCodes.PaymentOutsideBusinessDay,
                    "Ödeme yalnızca kaydedildiği iş günü içinde iptal edilebilir.");
            var day = BusinessDay.Of(payment.RecordedAt);
            if (await db.DailyReports.AnyAsync(r => r.BusinessDate == day, ct))
                return ApiProblems.Create(409, ErrorCodes.BusinessDayClosed, "Bu iş günü kapatıldı; ödemeleri iptal edilemez.");

            var table = await db.DiningTables.SingleAsync(t => t.Id == bill.TableId, ct);
            tableNo = table.No;

            // 5) Kapalı adisyon yeniden açılır (madde 39). Masa pasifse ya da masada başka açık adisyon varsa iptal yapılmaz.
            if (bill.Status == BillStatus.Closed)
            {
                if (!table.IsActive)
                    return ApiProblems.Create(409, ErrorCodes.TableInactive,
                        "Masa pasif; kapalı adisyon yeniden açılamaz. Düzeltme kullanın.");
                if (await db.Bills.AnyAsync(b => b.TableId == bill.TableId && b.Id != bill.Id && b.Status == BillStatus.Open, ct))
                    return TableHasOpenBill();
                bill.Status = BillStatus.Open;
                bill.ClosedAt = null;
            }

            // 6) Ödeme silinmez; iptal alanları birlikte yazılır.
            payment.CancelledAt = now;
            payment.CancelledByStaffId = staffId;
            payment.CancelApprovedByStaffId = approverId;
            payment.CancelReason = reason;
            db.AuditLogs.Add(new AuditLog
            {
                At = now,
                StaffId = staffId,
                EntityType = nameof(Payment),
                EntityId = payment.Id,
                Action = AuditAction.PaymentCancelled,
                OldValue = JsonSerializer.SerializeToDocument(
                    new { method = payment.Method.ToString(), amount = payment.Amount }, JsonSerializerOptions.Web),
                NewValue = JsonSerializer.SerializeToDocument(new { approvedBy = approverId }, JsonSerializerOptions.Web),
                Note = reason,
            });

            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Bu arada masada yeni adisyon açıldı (masada tek açık adisyon olabilir).
            return TableHasOpenBill();
        }

        var billDto = (await BillMapper.LoadAsync(db, bill.Id, ct))!;

        // 7) Olay kayıttan sonra yayınlanır; gönderilemezse iptal geri alınmaz (Bölüm 7.1).
        try
        {
            await notifier.PaymentCancelledAsync(
                new PaymentCancelledPayload(bill.Id, tableNo, payment.Id, billDto.Remaining, billDto.Status), ct);
        }
        catch (Exception ex)
        {
            loggers.CreateLogger("Kroren.Payments").LogWarning(ex, "Ödeme {PaymentId} iptali için olay gönderilemedi.", payment.Id);
        }

        return Results.Ok(new CancelPaymentResponse(billDto.Payments.Single(p => p.Id == payment.Id), billDto));
    }

    private static IResult TableHasOpenBill() =>
        ApiProblems.Create(409, ErrorCodes.TableHasOpenBill,
            "Masada başka açık adisyon var; kapalı adisyon yeniden açılamaz. Düzeltme kullanın.");
}
