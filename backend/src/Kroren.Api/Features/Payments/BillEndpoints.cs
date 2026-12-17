using System.Security.Claims;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Common;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Kroren.Api.Features.Tables;

namespace Kroren.Api.Features.Payments;

/// <summary>
/// Adisyon görüntüleme ve ödeme kaydı (H4). CONTRACT Bölüm 5.3, Bölüm 4 (madde 2–5, 12, 15, 19).
/// </summary>
public static class BillEndpoints
{
    public const string IdempotencyHeader = "Idempotency-Key";
    private const int IdempotencyKeyMaxLength = 64;

    /// <summary>GET /api/bills/{id}</summary>
    public static async Task<IResult> GetAsync(int id, AppDbContext db, CancellationToken ct)
    {
        var bill = await BillMapper.LoadAsync(db, id, ct);
        return bill is null ? NotFound() : Results.Ok(bill);
    }

    /// <summary>
    /// POST /api/bills/{id}/payments — tutar bazlı ya da ürün bazlı ödeme. Kalan 0 olunca adisyon kapanır ve masanın oturumları biter.
    /// </summary>
    public static async Task<IResult> RecordPaymentAsync(
        int id,
        RecordPaymentRequest request,
        HttpContext http,
        ClaimsPrincipal user,
        AppDbContext db,
        TimeProvider time,
        IRestaurantNotifier notifier,
        ILoggerFactory loggers,
        CancellationToken ct)
    {
        // 1) Mükerrer istek anahtarı zorunludur (madde 12).
        var key = http.Request.Headers[IdempotencyHeader].ToString().Trim();
        if (key.Length is 0 or > IdempotencyKeyMaxLength)
            return ApiProblems.Create(400, ErrorCodes.ValidationFailed,
                "Idempotency-Key başlığı zorunludur ve en fazla 64 karakter olabilir.");

        // 2) İstek biçimi: yöntem zorunlu; tutar ve ürün listesi birlikte gönderilemez.
        if (request.Method is not { } method)
            return ApiProblems.Create(400, ErrorCodes.ValidationFailed, "Ödeme yöntemi (Cash ya da Card) zorunludur.");
        if ((request.Amount is null) == (request.Items is null))
            return ApiProblems.Create(400, ErrorCodes.ValidationFailed, "Ya tutar ya da ürün listesi gönderin (ikisi birlikte olmaz).");
        if (request.Items is { } selected && InvalidLines(selected))
            return InvalidLinesProblem();

        var staffId = int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var now = time.GetUtcNow();

        Payment payment;
        Bill bill;
        decimal remainingAfter;
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            // 3) Adisyon kilitlenir: aynı anda iki ödeme gelirse ikincisi birincinin bitmesini bekler,
            //    böylece ikisi birden kalan tutarı geçemez.
            var locked = await db.Bills
                .FromSql($"SELECT * FROM bills WHERE id = {id} FOR UPDATE")
                .FirstOrDefaultAsync(ct);
            if (locked is null)
                return NotFound();
            bill = locked;

            // Aynı anahtarla gelen ikinci istek: yeni kayıt yok, ilk ödemenin yanıtı döner.
            var replayId = await db.Payments.Where(p => p.IdempotencyKey == key).Select(p => (int?)p.Id).FirstOrDefaultAsync(ct);
            if (replayId is not null)
                return await ReplayAsync(db, replayId.Value, id, ct);

            // 4) Kalan tutar her seferinde hesaplanır, saklanmaz (madde 2–4).
            var lines = await db.OrderItems
                .Where(i => i.BillId == id)
                .Select(i => new BillLine(i.Order.Status, i.UnitPrice, i.Quantity, i.IsCancelled))
                .ToListAsync(ct);
            var paidAmounts = await db.Payments
                .Where(p => p.BillId == id && p.CancelledAt == null)
                .Select(p => p.Amount)
                .ToListAsync(ct);
            var remaining = BillCalculator.Remaining(BillCalculator.Total(lines), BillCalculator.Paid(paidAmounts));

            // Ürün bazlı ödemede tutarı sunucu hesaplar (madde 40); seçilen adetler ödenmemiş adedi aşamaz (madde 41).
            decimal amount;
            if (request.Items is { } itemLines)
            {
                var payable = await LoadPayableAsync(db, itemLines, ct);
                var problems = PaymentItemRules.FindProblems(id, itemLines, payable);
                if (problems.Count > 0)
                    return NotPayable(problems);
                amount = PaymentItemRules.Amount(itemLines, payable);
            }
            else
            {
                amount = request.Amount!.Value;
            }

            switch (BillCalculator.CheckPayment(amount, remaining, bill.Status))
            {
                case ErrorCodes.ValidationFailed:
                    return ApiProblems.Create(400, ErrorCodes.ValidationFailed,
                        "Tutar 0'dan büyük olmalı ve en fazla 2 ondalık basamak içermeli.");
                case ErrorCodes.BillClosed:
                    return ApiProblems.Create(409, ErrorCodes.BillClosed, "Adisyon kapanmış.");
                case ErrorCodes.AmountExceedsRemaining:
                    return ApiProblems.Create(409, ErrorCodes.AmountExceedsRemaining,
                        "Tutar kalan tutardan fazla olamaz.", null, $"Kalan tutar {remaining:0.00}, girilen tutar {amount:0.00}.");
            }

            // 5) Kayıt.
            payment = new Payment
            {
                BillId = id,
                Method = method,
                Amount = amount,
                RecordedAt = now,
                RecordedByStaffId = staffId,
                IdempotencyKey = key,
            };
            foreach (var line in request.Items ?? [])
                payment.Items.Add(new PaymentItem { OrderItemId = line.OrderItemId, Quantity = line.Quantity });
            db.Payments.Add(payment);

            remainingAfter = remaining - amount;
            if (BillCalculator.ShouldClose(remainingAfter))
            {
                // Kalan 0: adisyon kapanır (madde 5), masanın oturumları biter (madde 15, 19).
                bill.Status = BillStatus.Closed;
                bill.ClosedAt = now;
                await db.TableSessions
                    .Where(s => s.TableId == bill.TableId && s.RevokedAt == null)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(x => x.RevokedAt, now)
                        .SetProperty(x => x.RevokeReason, SessionEndReason.BillClosed), ct);
            }

            await db.SaveChangesAsync(ct);

            db.AuditLogs.Add(new AuditLog
            {
                At = now,
                StaffId = staffId,
                EntityType = nameof(Payment),
                EntityId = payment.Id,
                Action = AuditAction.PaymentRecorded,
                NewValue = JsonSerializer.SerializeToDocument(
                    new { method = method.ToString(), amount }, JsonSerializerOptions.Web),
            });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Aynı anahtar başka bir adisyonda kullanılmış ya da aynı anda yazılmış.
            db.ChangeTracker.Clear();
            var existing = await db.Payments.Where(p => p.IdempotencyKey == key).Select(p => (int?)p.Id).FirstOrDefaultAsync(ct);
            if (existing is null)
                throw;
            return await ReplayAsync(db, existing.Value, id, ct);
        }

        // 6) Olaylar kayıttan sonra yayınlanır; gönderilemezse ödeme geri alınmaz (Bölüm 7.1).
        var tableNo = await db.DiningTables.Where(t => t.Id == bill.TableId).Select(t => t.No).FirstAsync(ct);
        try
        {
            await notifier.PaymentRecordedAsync(new PaymentRecordedPayload(
                id, tableNo, payment.Id, method, payment.Amount, remainingAfter, bill.Status), ct);
            if (bill.Status == BillStatus.Closed)
                await notifier.SessionEndedAsync(bill.TableId, new SessionEndedPayload(tableNo, SessionEndReason.BillClosed), ct);
        }
        catch (Exception ex)
        {
            loggers.CreateLogger("Kroren.Payments").LogWarning(ex, "Ödeme {PaymentId} için olay gönderilemedi.", payment.Id);
        }
        await TableEvents.PublishAsync(db, notifier, loggers, [bill.TableId], ct);

        return await CreatedAsync(db, payment.Id, id, ct);
    }

    /// <summary>
    /// POST /api/bills/{id}/payment-quote — seçilen satırların tutarını hesaplar, hiçbir şey kaydetmez.
    /// Ödemeyle aynı denetimleri yapar; ön yüz tutar hesaplamadığı için kasiyer tutarı buradan alır.
    /// </summary>
    public static async Task<IResult> QuoteAsync(int id, PaymentQuoteRequest request, AppDbContext db, CancellationToken ct)
    {
        if (request.Items is not { } lines || InvalidLines(lines))
            return InvalidLinesProblem();

        var status = await db.Bills.Where(b => b.Id == id).Select(b => (BillStatus?)b.Status).FirstOrDefaultAsync(ct);
        if (status is null)
            return NotFound();
        if (status == BillStatus.Closed)
            return ApiProblems.Create(409, ErrorCodes.BillClosed, "Adisyon kapanmış.");

        var payable = await LoadPayableAsync(db, lines, ct);
        var problems = PaymentItemRules.FindProblems(id, lines, payable);
        if (problems.Count > 0)
            return NotPayable(problems);

        return Results.Ok(new PaymentQuoteResponse(PaymentItemRules.Amount(lines, payable)));
    }

    /// <summary>Seçilen satırlar, onların sipariş durumu ve iptal edilmemiş ödemelerle ödenmiş adetleri.</summary>
    private static async Task<Dictionary<int, PayableItem>> LoadPayableAsync(
        AppDbContext db, IReadOnlyList<PaymentItemDto> lines, CancellationToken ct)
    {
        var ids = lines.Select(l => l.OrderItemId).ToList();
        var paid = await db.PaymentItems
            .Where(p => ids.Contains(p.OrderItemId) && p.Payment.CancelledAt == null)
            .GroupBy(p => p.OrderItemId)
            .Select(g => new { OrderItemId = g.Key, Quantity = g.Sum(p => p.Quantity) })
            .ToDictionaryAsync(x => x.OrderItemId, x => x.Quantity, ct);
        var items = await db.OrderItems
            .Where(i => ids.Contains(i.Id))
            .Select(i => new { i.Id, i.BillId, i.Order.Status, i.IsCancelled, i.Quantity, i.UnitPrice })
            .ToListAsync(ct);

        return items.ToDictionary(
            i => i.Id,
            i => new PayableItem(i.Id, i.BillId, i.Status, i.IsCancelled, i.Quantity, paid.GetValueOrDefault(i.Id), i.UnitPrice));
    }

    private static bool InvalidLines(IReadOnlyList<PaymentItemDto> lines) =>
        lines.Count == 0
        || lines.Any(l => l.Quantity < 1)
        || lines.Select(l => l.OrderItemId).Distinct().Count() != lines.Count;

    private static IResult InvalidLinesProblem() =>
        ApiProblems.Create(400, ErrorCodes.ValidationFailed, "En az bir ürün seçin; her satır bir kez seçilmeli ve adet en az 1 olmalı.");

    private static IResult NotPayable(IReadOnlyList<PaymentItemProblem> problems) =>
        ApiProblems.Create(409, ErrorCodes.OrderItemNotPayable, "Seçilen ürünlerden bazıları ödenemez.",
            problems.Select(p => new { orderItemId = p.OrderItemId, reason = p.Reason }).ToList());

    private static async Task<IResult> ReplayAsync(AppDbContext db, int paymentId, int billId, CancellationToken ct)
    {
        var paymentBillId = await db.Payments.Where(p => p.Id == paymentId).Select(p => p.BillId).FirstAsync(ct);
        if (paymentBillId != billId)
            return ApiProblems.Create(400, ErrorCodes.ValidationFailed, "Bu Idempotency-Key başka bir ödemede kullanılmış.");
        return await CreatedAsync(db, paymentId, billId, ct);
    }

    private static async Task<IResult> CreatedAsync(AppDbContext db, int paymentId, int billId, CancellationToken ct)
    {
        var bill = (await BillMapper.LoadAsync(db, billId, ct))!;
        var payment = bill.Payments.Single(p => p.Id == paymentId);
        return Results.Created($"/api/bills/{billId}", new RecordPaymentResponse(payment, bill));
    }

    private static IResult NotFound() =>
        ApiProblems.Create(404, ErrorCodes.NotFound, "Adisyon bulunamadı.");
}
