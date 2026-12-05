// docs/CONTRACT.md Bölüm 7'nin kod karşılığı. Sözleşme dosyasıdır.

namespace Kroren.Api.Shared.Contract;

public static class HubEvents
{
    public const string ReceiveNewOrder = "ReceiveNewOrder";
    public const string OrderStatusChanged = "OrderStatusChanged";
    public const string PaymentRecorded = "PaymentRecorded";
    public const string TableStatusChanged = "TableStatusChanged";
    public const string StockUpdated = "StockUpdated";
    public const string WaiterCalled = "WaiterCalled";
    public const string PrintJobCreated = "PrintJobCreated";
    public const string PrintJobStatusChanged = "PrintJobStatusChanged";
}

public static class HubGroups
{
    public const string Staff = "staff";
    public const string Printer = "printer";

    public static string Table(int tableId) => $"table-{tableId}";
}
