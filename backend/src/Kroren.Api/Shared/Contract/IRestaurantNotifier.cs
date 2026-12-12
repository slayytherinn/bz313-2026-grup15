// docs/CONTRACT.md Bölüm 7.1'in kod karşılığı. Sözleşme dosyasıdır.

namespace Kroren.Api.Shared.Contract;

/// <summary>
/// Anlık bildirimleri yayınlar. Arka uç kodu hub'a doğrudan erişmez; bu arayüzü enjekte edip çağırır.
/// Uygulaması: Hubs/RestaurantNotifier (D · Haberleşme).
/// Olay, veritabanı kaydı başarıyla tamamlandıktan SONRA çağrılır.
/// </summary>
public interface IRestaurantNotifier
{
    /// <summary>ReceiveNewOrder → staff. Veri: Order nesnesi (CONTRACT.md Bölüm 5.5).</summary>
    Task NewOrderAsync(object order, CancellationToken ct = default);

    /// <summary>OrderStatusChanged → staff ve table-{tableId}.</summary>
    Task OrderStatusChangedAsync(int tableId, OrderStatusChangedPayload payload, CancellationToken ct = default);

    /// <summary>PaymentRecorded → staff.</summary>
    Task PaymentRecordedAsync(PaymentRecordedPayload payload, CancellationToken ct = default);

    /// <summary>TableStatusChanged → staff. Veri: Table nesnesi (CONTRACT.md Bölüm 5.5).</summary>
    Task TableStatusChangedAsync(object table, CancellationToken ct = default);

    /// <summary>ProductAvailabilityChanged → staff ve tables. "Tükendi" işareti değişince ya da ürün menüye eklenip menüden kaldırılınca.</summary>
    Task ProductAvailabilityChangedAsync(ProductAvailabilityChangedPayload payload, CancellationToken ct = default);

    /// <summary>WaiterCalled → staff.</summary>
    Task WaiterCalledAsync(WaiterCalledPayload payload, CancellationToken ct = default);

    /// <summary>PrintJobCreated → printer. Veri: PrintJob nesnesi (CONTRACT.md Bölüm 8).</summary>
    Task PrintJobCreatedAsync(object printJob, CancellationToken ct = default);

    /// <summary>PrintJobStatusChanged → staff.</summary>
    Task PrintJobStatusChangedAsync(PrintJobStatusChangedPayload payload, CancellationToken ct = default);

    /// <summary>SessionEnded → table-{tableId}.</summary>
    Task SessionEndedAsync(int tableId, SessionEndedPayload payload, CancellationToken ct = default);

    /// <summary>PaymentCancelled → staff. Ödeme iptal edilince; düzeltmede eski ödeme için de.</summary>
    Task PaymentCancelledAsync(PaymentCancelledPayload payload, CancellationToken ct = default);
}
