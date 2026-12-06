// docs/CONTRACT.md Bölüm 2'nin kod karşılığı.
// Bu dosya sözleşmedir: değişiklik yalnızca contract/ önekli ayrı bir PR ile yapılır.
// Ön yüzdeki frontend/src/shared/contract/ tanımlarıyla birebir aynı adları taşır.

namespace Kroren.Api.Shared.Contract;

public enum StaffRole
{
    Manager,
    Cashier,
    Waiter,
    Printer,
}

public enum OrderStatus
{
    PendingApproval,
    Approved,
    Rejected,
    Cancelled,
}

public enum BillStatus
{
    Open,
    Closed,
}

public enum PaymentMethod
{
    Cash,
    Card,
}

public enum PrintJobType
{
    New,
    Update,
    Cancel,
}

public enum PrintJobStatus
{
    Pending,
    Printed,
    Failed,
}

/// <summary>Saklanmaz; açık adisyon ve onay bekleyen siparişlere göre hesaplanır.</summary>
public enum TableStatus
{
    Empty,
    Occupied,
    HasPendingOrder,
}

public enum WaiterCallStatus
{
    Open,
    Closed,
}

public enum SessionEndReason
{
    BillClosed,
    QrRenewed,
    TableDeactivated,
}

public enum AuditAction
{
    OrderApproved,
    OrderRejected,
    OrderItemsChanged,
    OrderCancelled,
    PaymentRecorded,
    PriceChanged,
    StockChanged,
    ProductMenuChanged,
}
