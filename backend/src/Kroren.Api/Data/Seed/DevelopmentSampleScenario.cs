using System.Text.Json;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Data.Seed;

/// <summary>
/// Deneme verisindeki örnek senaryo (docs/CONTRACT.md Bölüm 9): Masa 7'de açık adisyon; kasa1'in onayladığı
/// 2 × Mercimek Çorbası (Limonsuz) + 1 × Ayran = 215,00 TL; 100,00 TL nakit ödeme; kalan 115,00 TL.
/// Masa, menü ve personel deneme verisinden sonra ayrı bir adım olarak yüklenir; yeni masa, ürün ya da personel eklemez.
/// Yalnızca adisyon tablosu boşken ve gereken kayıtlar varken yazar; ikinci çağrı bir şey yapmaz.
/// Numaraları veritabanı verir; bütün kayıtların zamanı yükleme anıdır (aynı iş gününde kalsın diye).
/// Sahibi: Kişi 2 (sipariş, ödeme).
/// </summary>
public sealed class DevelopmentSampleScenario(AppDbContext db, TimeProvider time)
{
    public const int TableNo = 7;
    public const string CashierUsername = "kasa1";
    public const int SoupProductId = 101;
    public const int AyranProductId = 201;
    public const int LemonIngredientId = 1;
    public const decimal CashAmount = 100.00m;
    public const string CustomerNote = "Çorbalar sıcak olsun.";
    public const string OrderIdempotencyKey = "deneme-ornek-senaryo";

    /// <returns>Senaryo yazıldıysa true; adisyon tablosu doluysa ya da gereken kayıtlardan biri yoksa false.</returns>
    public async Task<bool> SeedAsync(CancellationToken ct = default)
    {
        if (await db.Bills.AnyAsync(ct))
            return false;

        var table = await db.DiningTables.SingleOrDefaultAsync(t => t.No == TableNo, ct);
        var cashier = await db.Staff.SingleOrDefaultAsync(s => s.Username == CashierUsername, ct);
        var soup = await db.Products.FindAsync([SoupProductId], ct);
        var ayran = await db.Products.FindAsync([AyranProductId], ct);
        var lemon = await db.Ingredients.FindAsync([LemonIngredientId], ct);
        if (table is null || cashier is null || soup is null || ayran is null || lemon is null)
            return false;

        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Adisyon, onaylanmış sipariş (satırlarda sipariş anındaki ad ve fiyat) ve nakit ödeme
        var bill = new Bill { TableId = table.Id, OpenedAt = now };
        var order = new Order
        {
            Bill = bill,
            Status = OrderStatus.Approved,
            CustomerNote = CustomerNote,
            CreatedAt = now,
            DecidedAt = now,
            DecidedByStaffId = cashier.Id,
            IdempotencyKey = OrderIdempotencyKey,
        };
        var soupLine = Line(order, bill, soup, quantity: 2);
        soupLine.RemovedIngredients.Add(new OrderItemRemovedIngredient { IngredientId = lemon.Id });
        var ayranLine = Line(order, bill, ayran, quantity: 1);
        var payment = new Payment
        {
            Bill = bill,
            Method = PaymentMethod.Cash,
            Amount = CashAmount,
            RecordedAt = now,
            RecordedByStaffId = cashier.Id,
        };
        db.Bills.Add(bill);
        db.Orders.Add(order);
        db.OrderItems.AddRange(soupLine, ayranLine);
        db.Payments.Add(payment);
        await db.SaveChangesAsync(ct);

        // Gerçek akışta bu işlemlerin yazdığı kayıtlar: iki değişiklik kaydı ve basılmış fiş işi
        // (fiş programı açılışta eski fişi basmasın diye Printed)
        db.AuditLogs.AddRange(
            new AuditLog
            {
                At = now,
                StaffId = cashier.Id,
                EntityType = nameof(Order),
                EntityId = order.Id,
                Action = AuditAction.OrderApproved,
                OldValue = Json(new { status = nameof(OrderStatus.PendingApproval) }),
                NewValue = Json(new { status = nameof(OrderStatus.Approved) }),
            },
            new AuditLog
            {
                At = now,
                StaffId = cashier.Id,
                EntityType = nameof(Payment),
                EntityId = payment.Id,
                Action = AuditAction.PaymentRecorded,
                NewValue = Json(new { method = nameof(PaymentMethod.Cash), amount = CashAmount }),
            });
        var printJob = new PrintJob
        {
            Order = order,
            Type = PrintJobType.New,
            Status = PrintJobStatus.Printed,
            Payload = Json(new { }),
            CreatedAt = now,
            PrintedAt = now,
            Attempts = 1,
        };
        db.PrintJobs.Add(printJob);
        await db.SaveChangesAsync(ct);

        // Fişin basılacak hâli (Bölüm 8) kendi numarasını taşıdığı için numara alındıktan sonra yazılır
        printJob.Payload = Json(new
        {
            id = printJob.Id,
            type = nameof(PrintJobType.New),
            orderId = order.Id,
            tableNo = table.No,
            previousTableNo = (int?)null,
            createdAt = now.UtcDateTime,
            lines = new[]
            {
                PrintLine(soupLine, [lemon.Name.Tr]),
                PrintLine(ayranLine, []),
            },
            note = CustomerNote,
        });
        await db.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);
        return true;
    }

    private static OrderItem Line(Order order, Bill bill, Product product, int quantity) => new()
    {
        Order = order,
        Bill = bill,
        ProductId = product.Id,
        ProductNameTr = product.Name.Tr,
        UnitPrice = product.Price,
        Quantity = quantity,
    };

    private static object PrintLine(OrderItem line, string[] removedIngredients) => new
    {
        name = line.ProductNameTr,
        quantity = line.Quantity,
        previousQuantity = (int?)null,
        removedIngredients,
        bundleItems = Array.Empty<object>(),
    };

    private static JsonDocument Json(object value) => JsonSerializer.SerializeToDocument(value, JsonSerializerOptions.Web);
}
