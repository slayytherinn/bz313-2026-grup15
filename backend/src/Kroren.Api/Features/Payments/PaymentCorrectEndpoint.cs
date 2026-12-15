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

/// <summary>POST /api/payments/{id}/correct isteği. Yönetici approvalPin göndermez.</summary>
public record CorrectPaymentRequest(string? Reason, string? ApprovalPin, IReadOnlyList<NewPaymentLine>? Payments);

public record NewPaymentLine(PaymentMethod? Method, decimal? Amount);

public record CorrectPaymentResponse(PaymentDto CancelledPayment, IReadOnlyList<PaymentDto> NewPayments, BillDto Bill);

/// <summary>
/// Ödeme düzeltmesi (yöntem değişikliği, yanlış kart, bölme). CONTRACT Bölüm 4 (madde 36–38, 43), Bölüm 5.3.
/// Eski ödeme iptal edilir, toplamı aynı olan yeni ödemeler aynı işlemde girilir; adisyonun durumu değişmez.
/// </summary>
public static class PaymentCorrectEndpoint
{
    public static async Task<IResult> CorrectAsync(
        int id,
        CorrectPaymentRequest request,
        HttpContext http,
        ClaimsPrincipal user,
        AppDbContext db,
        TimeProvider time,
        IPasswordHasher<Staff> hasher,
        IRestaurantNotifier notifier,
        ILoggerFactory loggers,
        CancellationToken ct)
    {
        // 1) Mükerrer istek anahtarı zorunlu; neden 3–200 karakter; her yeni ödemenin yöntemi ve tutarı var.
        var key = http.Request.Headers[BillEndpoints.IdempotencyHeader].ToString().Trim();
        if (key.Length is 0 or > 64)
            return Invalid("Idempotency-Key başlığı zorunludur ve en fazla 64 karakter olabilir.");
        if (OrderRules.CheckReason(request.Reason) is not null)
            return Invalid("Düzeltme nedeni 3–200 karakter olmalı.");
        if (request.Payments is not { Count: > 0 } lines || lines.Any(l => l.Method is null || l.Amount is null))
            return Invalid("En az bir yeni ödeme girilmeli; her ödemenin yöntemi ve tutarı olmalı.");
        var reason = request.Reason!.Trim();

        // 2) Yönetici doğrudan; kasiyer yönetici onay PIN'iyle (madde 38).
        var staffId = int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
        if (await PaymentChangeGuard.ResolveApproverAsync(user, staffId, request.ApprovalPin, db, hasher, ct) is not { } approverId)
            return PaymentChangeGuard.InvalidPin();

        var billId = await db.Payments.Where(p => p.Id == id).Select(p => (int?)p.BillId).FirstOrDefaultAsync(ct);
        if (billId is null)
            return ApiProblems.Create(404, ErrorCodes.NotFound, "Ödeme bulunamadı.");

        var now = time.GetUtcNow();
        Payment old;
        List<Payment> added;
        int tableNo;
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            // 3) Adisyon kilitlenir: aynı ödemeye aynı anda gelen iki düzeltmeden ikincisi birincinin bitmesini bekler.
            await db.Bills.FromSql($"SELECT * FROM bills WHERE id = {billId} FOR UPDATE").AsNoTracking().ToListAsync(ct);

            // Aynı anahtarla gelen ikinci istek: yeni kayıt yok, ilk düzeltmenin yanıtı döner.
            if (await ReplayAsync(db, key, id, billId.Value, ct) is { } replay)
                return replay;

            old = await db.Payments.Include(p => p.Items).SingleAsync(p => p.Id == id, ct);
            if (await PaymentChangeGuard.CheckAsync(db, old, now, ct) is { } problem)
                return problem;

            // 4) Yeni ödemelerin toplamı eski tutara eşit olmalı (madde 37).
            if (PaymentCancelRules.CheckNewPayments(old.Amount, lines.Select(l => l.Amount!.Value).ToList()) is { } message)
                return Invalid(message);

            // 5) Eski ödeme iptal edilir; yeni ödemeler eski ödemeyi gösterir. Anahtar yalnızca ilk yeni ödemeye yazılır.
            old.CancelledAt = now;
            old.CancelledByStaffId = staffId;
            old.CancelApprovedByStaffId = approverId;
            old.CancelReason = reason;

            added = lines.Select((l, i) => new Payment
            {
                BillId = old.BillId,
                Method = l.Method!.Value,
                Amount = l.Amount!.Value,
                RecordedAt = now,
                RecordedByStaffId = staffId,
                CorrectedFromPaymentId = old.Id,
                IdempotencyKey = i == 0 ? key : null,
            }).ToList();

            // Eski ödeme ürün bazlıysa ürünleri ilk yeni ödemeye taşınır; eski bağlantı silinmez (madde 42, 43).
            foreach (var item in old.Items)
                added[0].Items.Add(new PaymentItem { OrderItemId = item.OrderItemId, Quantity = item.Quantity });
            db.Payments.AddRange(added);
            await db.SaveChangesAsync(ct);

            db.AuditLogs.Add(new AuditLog
            {
                At = now,
                StaffId = staffId,
                EntityType = nameof(Payment),
                EntityId = old.Id,
                Action = AuditAction.PaymentCorrected,
                OldValue = Json(new { method = old.Method.ToString(), amount = old.Amount }),
                NewValue = Json(new
                {
                    payments = added.Select(p => new { id = p.Id, method = p.Method.ToString(), amount = p.Amount }),
                    approvedBy = approverId,
                }),
                Note = reason,
            });
            await db.SaveChangesAsync(ct);

            tableNo = await db.Bills.Where(b => b.Id == old.BillId).Select(b => b.Table.No).SingleAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Aynı anahtarla eşzamanlı gelen istek önce kaydedildi: onun yanıtı döner.
            db.ChangeTracker.Clear();
            return await ReplayAsync(db, key, id, billId.Value, ct)
                ?? Invalid("Bu Idempotency-Key başka bir ödemede kullanılmış.");
        }

        var bill = (await BillMapper.LoadAsync(db, old.BillId, ct))!;

        // 6) Olaylar kayıttan sonra: önce eski ödeme için PaymentCancelled, sonra her yeni ödeme için PaymentRecorded (Bölüm 7.1).
        try
        {
            await notifier.PaymentCancelledAsync(new PaymentCancelledPayload(bill.Id, tableNo, old.Id, bill.Remaining, bill.Status), ct);
            foreach (var payment in added)
                await notifier.PaymentRecordedAsync(new PaymentRecordedPayload(
                    bill.Id, tableNo, payment.Id, payment.Method, payment.Amount, bill.Remaining, bill.Status), ct);
        }
        catch (Exception ex)
        {
            loggers.CreateLogger("Kroren.Payments").LogWarning(ex, "Ödeme {PaymentId} düzeltmesi için olay gönderilemedi.", old.Id);
        }

        return Response(bill, old.Id, added.Select(p => p.Id).ToList());
    }

    /// <summary>Anahtar bu ödemenin düzeltmesinde kullanıldıysa ilk yanıt; başka bir ödemede kullanıldıysa 400; hiç kullanılmadıysa null.</summary>
    private static async Task<IResult?> ReplayAsync(AppDbContext db, string key, int paymentId, int billId, CancellationToken ct)
    {
        var existing = await db.Payments.AsNoTracking()
            .Where(p => p.IdempotencyKey == key)
            .Select(p => new { p.CorrectedFromPaymentId })
            .FirstOrDefaultAsync(ct);
        if (existing is null)
            return null;
        if (existing.CorrectedFromPaymentId != paymentId)
            return Invalid("Bu Idempotency-Key başka bir ödemede kullanılmış.");

        var bill = (await BillMapper.LoadAsync(db, billId, ct))!;
        var newIds = bill.Payments.Where(p => p.CorrectedFromPaymentId == paymentId).Select(p => p.Id).ToList();
        return Response(bill, paymentId, newIds);
    }

    private static IResult Response(BillDto bill, int oldId, IReadOnlyList<int> newIds) =>
        Results.Ok(new CorrectPaymentResponse(
            bill.Payments.Single(p => p.Id == oldId),
            bill.Payments.Where(p => newIds.Contains(p.Id)).OrderBy(p => p.Id).ToList(),
            bill));

    private static JsonDocument Json(object value) => JsonSerializer.SerializeToDocument(value, JsonSerializerOptions.Web);

    private static IResult Invalid(string detail) =>
        ApiProblems.Create(400, ErrorCodes.ValidationFailed, "İstek geçersiz.", detail: detail);
}
