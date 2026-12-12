// docs/CONTRACT.md Bölüm 7'deki olay verilerinin kod karşılığı. Sözleşme dosyasıdır.
// JSON'a camelCase olarak çevrilir: OrderId → orderId.

namespace Kroren.Api.Shared.Contract;

public sealed record OrderStatusChangedPayload(int OrderId, int TableNo, OrderStatus Status, PrintJobStatus? PrintStatus);

public sealed record PaymentRecordedPayload(
    int BillId, int TableNo, int PaymentId, PaymentMethod Method, decimal Amount, decimal Remaining, BillStatus BillStatus);

public sealed record ProductAvailabilityChangedPayload(int ProductId, bool IsAvailable);

public sealed record WaiterCalledPayload(int CallId, int TableNo, DateTimeOffset CreatedAt);

public sealed record PrintJobStatusChangedPayload(int PrintJobId, int? OrderId, int TableNo, PrintJobStatus Status, string? LastError);

public sealed record SessionEndedPayload(int TableNo, SessionEndReason Reason);

public sealed record PaymentCancelledPayload(int BillId, int TableNo, int PaymentId, decimal Remaining, BillStatus BillStatus);
