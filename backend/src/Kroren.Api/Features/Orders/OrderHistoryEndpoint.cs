using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Common;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Orders;

/// <summary>GET /api/orders/{id}/history yanıtı (CONTRACT Bölüm 5.4).</summary>
public record OrderHistoryDto(int OrderId, IReadOnlyList<OrderHistoryEntryDto> Entries);

public record OrderHistoryEntryDto(
    DateTimeOffset At, HistoryStaffDto Staff, AuditAction Action, string Description, decimal AmountChange, string? Reason);

public record HistoryStaffDto(int Id, string Username, string FullName);

/// <summary>
/// Siparişin değişiklik geçmişi (H10). Düzeltme ve iptal kayıtlarını okunur satırlara çevirir.
/// Onay ve ret kayıtları geçmişe girmez: değişiklik yapılmamış siparişte liste boştur.
/// </summary>
public static class OrderHistoryEndpoint
{
    public static async Task<IResult> HandleAsync(int id, AppDbContext db, CancellationToken ct)
    {
        if (!await db.Orders.AnyAsync(o => o.Id == id, ct))
            return ApiProblems.Create(404, ErrorCodes.NotFound, "Sipariş bulunamadı.");

        var logs = await db.AuditLogs
            .Include(l => l.Staff)
            .Where(l => l.EntityType == nameof(Order) && l.EntityId == id 
                && (l.Action == AuditAction.OrderItemsChanged || l.Action == AuditAction.OrderCancelled))
            .OrderBy(l => l.At).ThenBy(l => l.Id)
            .ToListAsync(ct);

        var entries = logs.Select(l => new OrderHistoryEntryDto(
            l.At,
            new HistoryStaffDto(l.Staff.Id, l.Staff.Username, l.Staff.FullName),
            l.Action,
            OrderHistoryText.Describe(l.Action, l.OldValue, l.NewValue),
            OrderHistoryText.AmountChange(l.NewValue),
            l.Note)).ToList();

        return Results.Ok(new OrderHistoryDto(id, entries));
    }
}

/// <summary>Değişiklik kaydını "1 × Ayran çıkarıldı" gibi bir cümleye çevirir. Veritabanına dokunmaz.</summary>
public static class OrderHistoryText
{
    public static string Describe(AuditAction action, JsonDocument? oldValue, JsonDocument? newValue)
    {
        if (action == AuditAction.OrderCancelled)
        {
            var items = Items(newValue).Select(i => $"{i.Quantity} × {i.Name}");
            var status = newValue?.RootElement.TryGetProperty("status", out var s) == true ? s.GetString() : null;
            var head = status == nameof(OrderStatus.Cancelled) ? "Sipariş iptal edildi" : "Siparişin ürünleri iptal edildi";
            return $"{head}: {string.Join(", ", items)}";
        }

        // OrderItemsChanged: eski ve yeni adet karşılaştırılır.
        var before = Items(oldValue).ToDictionary(i => i.OrderItemId, i => i.Quantity);
        var parts = Items(newValue).Select(i =>
        {
            var previous = before.GetValueOrDefault(i.OrderItemId);
            var diff = i.Quantity == 0 ? previous : Math.Abs(i.Quantity - previous);
            var verb = i.Quantity == 0 || i.Quantity < previous ? "çıkarıldı" : "eklendi";
            return $"{diff} × {i.Name} {verb}";
        });
        return string.Join(", ", parts);
    }

    public static decimal AmountChange(JsonDocument? newValue) =>
        newValue?.RootElement.TryGetProperty("amountChange", out var a) == true && a.ValueKind == JsonValueKind.Number
            ? a.GetDecimal()
            : 0.00m;

    private static IEnumerable<(int OrderItemId, string Name, int Quantity)> Items(JsonDocument? value)
    {
        if (value is null || !value.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
            yield break;
        foreach (var item in items.EnumerateArray())
            yield return (item.GetProperty("orderItemId").GetInt32(), item.GetProperty("name").GetString() ?? "", item.GetProperty("quantity").GetInt32());
    }
}
