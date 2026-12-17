using System.Security.Claims;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Features.Common;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Kroren.Api.Features.Tables;

namespace Kroren.Api.Features.Orders;

/// <summary>
/// POST /api/public/orders: müşteri masadan sipariş gönderir (H2). CONTRACT Bölüm 5.1 ve Bölüm 4.
/// </summary>
public static class SubmitOrderEndpoint
{
    public const string IdempotencyHeader = "Idempotency-Key";
    private const int IdempotencyKeyMaxLength = 64;

    public static async Task<IResult> HandleAsync(
        SubmitOrderRequest request,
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

        if (!int.TryParse(user.FindFirstValue(AuthClaims.TableId), out var tableId))
            return Results.Unauthorized();

        // 2) Aynı anahtarla ikinci istek: yeni kayıt oluşmaz, ilk siparişin yanıtı döner (madde 12).
        var replay = await ReplayAsync(db, key, tableId, ct);
        if (replay is not null)
            return replay;

        // 3) Kapatılmış iş gününde sipariş alınmaz (madde 45).
        var now = time.GetUtcNow();
        var today = BusinessDay.Of(now);
        if (await db.DailyReports.AnyAsync(r => r.BusinessDate == today, ct))
            return ApiProblems.Create(409, ErrorCodes.BusinessDayClosed,
                "Bugünün iş günü kapatıldı; yeni sipariş alınmıyor.");

        // 4) Sepet sınırları (Bölüm 1.3).
        IReadOnlyList<SubmitOrderItem> lines = request.Items ?? [];
        var ruleError = OrderRules.CheckNewOrder(lines.Select(l => l.Quantity).ToList(), request.CustomerNote);
        if (ruleError == ErrorCodes.EmptyCart)
            return ApiProblems.Create(400, ErrorCodes.EmptyCart, "Sepetiniz boş. Lütfen ürün ekleyin.");
        if (ruleError is not null)
            return ApiProblems.Create(400, ruleError,
                "Sipariş geçersiz: adet 1–20, en fazla 30 satır, not en fazla 200 karakter olmalı.");

        // 5) Ürünler satılabilir olmalı (madde 7, 8).
        var productIds = lines.Select(l => l.ProductId).Distinct().ToList();
        var products = await db.Products
            .AsNoTracking()
            .AsSplitQuery()
            .Include(p => p.Ingredients)
            .Include(p => p.BundleItems).ThenInclude(b => b.Product)
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);

        if (products.Count != productIds.Count)
            return ApiProblems.Create(400, ErrorCodes.ValidationFailed, "Siparişte bilinmeyen bir ürün var.");

        var unavailable = productIds
            .Select(id => products[id])
            .Where(p => !IsAvailable(p))
            .Select(p => new { productId = p.Id, productName = p.Name.Tr })
            .ToList();
        if (unavailable.Count > 0)
            return ApiProblems.Create(409, ErrorCodes.ProductUnavailable,
                "Siparişte şu an satılamayan ürün var.", unavailable);

        // 6) Yalnızca çıkarılabilir ve aktif malzemeler çıkarılabilir; paket menüde çıkarma yoktur (madde 30).
        foreach (var line in lines)
        {
            var product = products[line.ProductId];
            HashSet<int> removable = product.IsBundle
                ? []
                : product.Ingredients.Where(i => i.IsRemovable && i.IsActive).Select(i => i.Id).ToHashSet();

            if ((line.RemovedIngredientIds ?? []).Any(id => !removable.Contains(id)))
                return ApiProblems.Create(409, ErrorCodes.IngredientNotRemovable,
                    $"{product.Name.Tr} ürününden bu malzeme çıkarılamaz.");
        }

        // 7) Kayıt. Aynı anda iki istek gelirse benzersiz indeks birini reddeder:
        //    aynı anahtarsa ilk sipariş döner, masanın ilk adisyonu iki kez açılmak istendiyse yeniden denenir.
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var orderId = await SaveAsync(db, tableId, key, now, request.CustomerNote, lines, products, ct);
                var order = (await OrderMapper.LoadAsync(db, orderId, ct))!;
                await NotifyAsync(notifier, order, loggers, ct);
                await TableEvents.PublishAsync(db, notifier, loggers, [tableId], ct);
                return Results.Created($"/api/orders/{orderId}", order);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex) && attempt < 3)
            {
                db.ChangeTracker.Clear();
                replay = await ReplayAsync(db, key, tableId, ct);
                if (replay is not null)
                    return replay;
            }
        }
    }

    private static async Task<int> SaveAsync(
        AppDbContext db,
        int tableId,
        string key,
        DateTimeOffset now,
        string? note,
        IReadOnlyList<SubmitOrderItem> lines,
        IReadOnlyDictionary<int, Product> products,
        CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Masanın açık adisyonu kilitlenerek okunur: aynı anda bir ret adisyonu kapatıyorsa bu istek onu bekler
        // ve adisyon kapandıysa onu görmez, yeni adisyon açar (madde 1, 33).
        var bill = await db.Bills
            .FromSql($"SELECT * FROM bills WHERE table_id = {tableId} AND status = 'Open' FOR UPDATE")
            .FirstOrDefaultAsync(ct);
        if (bill is null)
        {
            bill = new Bill { TableId = tableId, OpenedAt = now };
            db.Bills.Add(bill);
        }

        var order = new Order
        {
            Bill = bill,
            CreatedAt = now,
            IdempotencyKey = key,
            CustomerNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
        };

        foreach (var line in lines)
        {
            var product = products[line.ProductId];

            // Ad ve fiyat sipariş anındaki değerlerdir; ön yüzün fiyatı dikkate alınmaz (madde 6, 29).
            var item = new OrderItem
            {
                Bill = bill,
                ProductId = product.Id,
                ProductNameTr = product.Name.Tr,
                UnitPrice = product.Price,
                Quantity = line.Quantity,
            };

            foreach (var ingredientId in (line.RemovedIngredientIds ?? []).Distinct())
                item.RemovedIngredients.Add(new OrderItemRemovedIngredient { IngredientId = ingredientId });

            order.Items.Add(item);
        }

        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return order.Id;
    }

    private static async Task<IResult?> ReplayAsync(AppDbContext db, string key, int tableId, CancellationToken ct)
    {
        var existing = await db.Orders
            .AsNoTracking()
            .Where(o => o.IdempotencyKey == key)
            .Select(o => new { o.Id, o.Bill.TableId })
            .FirstOrDefaultAsync(ct);

        if (existing is null)
            return null;

        if (existing.TableId != tableId)
            return ApiProblems.Create(400, ErrorCodes.ValidationFailed,
                "Bu Idempotency-Key başka bir siparişte kullanılmış.");

        var order = await OrderMapper.LoadAsync(db, existing.Id, ct);
        return Results.Created($"/api/orders/{existing.Id}", order);
    }

    /// <summary>Paket menü, kendisi ya da içindeki ürünlerden biri satılamıyorsa satılamaz (madde 7, 8).</summary>
    private static bool IsAvailable(Product product) =>
        product.IsOnMenu
        && !product.IsSoldOut
        && (!product.IsBundle || product.BundleItems.All(b => b.Product.IsOnMenu && !b.Product.IsSoldOut));

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    private static async Task NotifyAsync(
        IRestaurantNotifier notifier, OrderDto order, ILoggerFactory loggers, CancellationToken ct)
    {
        try
        {
            await notifier.NewOrderAsync(order, ct);
        }
        catch (Exception ex)
        {
            // Olay gönderilemezse sipariş geri alınmaz; istemciler yeniden bağlanınca listeyi yükler (Bölüm 7.1).
            loggers.CreateLogger("Kroren.Orders").LogWarning(ex, "ReceiveNewOrder gönderilemedi (sipariş {OrderId}).", order.Id);
        }
    }
}
