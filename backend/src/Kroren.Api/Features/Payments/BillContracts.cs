using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Orders;
using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Features.Payments;

/// <summary>Bill nesnesi. CONTRACT Bölüm 5.5.</summary>
public record BillDto(
    int Id,
    int TableNo,
    BillStatus Status,
    DateTimeOffset OpenedAt,
    DateTimeOffset? ClosedAt,
    IReadOnlyList<BillItemDto> Items,
    IReadOnlyList<OrderDto> PendingOrders,
    IReadOnlyList<PaymentDto> Payments,
    decimal Total,
    decimal Paid,
    decimal Remaining);

/// <summary>Adisyona yazılmış satır: onaylanmış ve iptal edilmemiş.</summary>
public record BillItemDto(
    int OrderItemId,
    int OrderId,
    LocalizedText ProductName,
    decimal UnitPrice,
    int Quantity,
    decimal LineTotal,
    int PaidQuantity,
    int? TransferredFromTableNo);

public record PaymentDto(
    int Id,
    PaymentMethod Method,
    decimal Amount,
    DateTimeOffset RecordedAt,
    StaffRefDto RecordedBy,
    IReadOnlyList<PaymentItemDto> Items,
    int? CorrectedFromPaymentId,
    DateTimeOffset? CancelledAt,
    StaffRefDto? CancelledBy,
    StaffRefDto? CancelApprovedBy,
    string? CancelReason);

public record PaymentItemDto(int OrderItemId, int Quantity);

/// <summary>POST /api/bills/{id}/payments isteği: tutar bazlı ({ method, amount }) ya da ürün bazlı ({ method, items }).</summary>
public record RecordPaymentRequest(PaymentMethod? Method, decimal? Amount, IReadOnlyList<PaymentItemDto>? Items);

public record RecordPaymentResponse(PaymentDto Payment, BillDto Bill);

/// <summary>POST /api/bills/{id}/payment-quote isteği.</summary>
public record PaymentQuoteRequest(IReadOnlyList<PaymentItemDto>? Items);

/// <summary>POST /api/bills/{id}/payment-quote yanıtı: seçilen satırların tutarı.</summary>
public record PaymentQuoteResponse(decimal Amount);
