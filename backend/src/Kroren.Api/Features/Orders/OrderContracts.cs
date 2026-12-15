using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Features.Orders;

/// <summary>POST /api/public/orders isteği. CONTRACT Bölüm 5.1.</summary>
public record SubmitOrderRequest(IReadOnlyList<SubmitOrderItem>? Items, string? CustomerNote);

/// <summary>Sepetteki bir satır. Fiyat gönderilmez; sunucu belirler (Bölüm 4, madde 29).</summary>
public record SubmitOrderItem(int ProductId, int Quantity, IReadOnlyList<int>? RemovedIngredientIds);

/// <summary>Order nesnesi. CONTRACT Bölüm 5.5.</summary>
public record OrderDto(
    int Id,
    int TableNo,
    int BillId,
    OrderStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? DecidedAt,
    StaffRefDto? DecidedBy,
    string? RejectReason,
    DateTimeOffset? CancelledAt,
    StaffRefDto? CancelledBy,
    string? CustomerNote,
    PrintJobStatus? PrintStatus,
    IReadOnlyList<OrderItemDto> Items,
    decimal Total);

public record OrderItemDto(
    int Id,
    int ProductId,
    LocalizedText ProductName,
    int BillId,
    decimal UnitPrice,
    int Quantity,
    decimal LineTotal,
    bool IsCancelled,
    IReadOnlyList<IngredientRefDto> RemovedIngredients);

public record IngredientRefDto(int Id, LocalizedText Name);

public record StaffRefDto(int Id, string FullName);
