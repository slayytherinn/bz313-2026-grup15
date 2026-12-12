// docs/CONTRACT.md Bölüm 7'nin kod karşılığı. Sözleşme dosyasıdır.

namespace Kroren.Api.Shared.Contract;

public static class HubEvents
{
    public const string ReceiveNewOrder = "ReceiveNewOrder";
    public const string OrderStatusChanged = "OrderStatusChanged";
    public const string PaymentRecorded = "PaymentRecorded";
    public const string TableStatusChanged = "TableStatusChanged";
    public const string ProductAvailabilityChanged = "ProductAvailabilityChanged";
    public const string WaiterCalled = "WaiterCalled";
    public const string PrintJobCreated = "PrintJobCreated";
    public const string PrintJobStatusChanged = "PrintJobStatusChanged";
    public const string SessionEnded = "SessionEnded";
    public const string PaymentCancelled = "PaymentCancelled";
}

public static class HubGroups
{
    public const string Staff = "staff";
    public const string Printer = "printer";

    /// <summary>Bütün masaların müşteri oturumları. Müşteri oturumu hem buraya hem kendi masasının grubuna eklenir.</summary>
    public const string AllTables = "tables";

    public static string Table(int tableId) => $"table-{tableId}";
}
