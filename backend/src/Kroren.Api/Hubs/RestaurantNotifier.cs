using Kroren.Api.Shared.Contract;
using Microsoft.AspNetCore.SignalR;

namespace Kroren.Api.Hubs;

/// <summary>
/// IRestaurantNotifier'ın SignalR uygulaması. Hangi olayın hangi gruba gittiği docs/CONTRACT.md Bölüm 7'dedir.
/// Sahibi: D · Haberleşme ve donanım.
/// </summary>
public sealed class RestaurantNotifier(IHubContext<RestaurantHub> hub) : IRestaurantNotifier
{
    public Task NewOrderAsync(object order, CancellationToken ct = default) =>
        hub.Clients.Group(HubGroups.Staff).SendAsync(HubEvents.ReceiveNewOrder, order, ct);

    public Task OrderStatusChangedAsync(int tableId, OrderStatusChangedPayload payload, CancellationToken ct = default) =>
        hub.Clients.Groups(HubGroups.Staff, HubGroups.Table(tableId)).SendAsync(HubEvents.OrderStatusChanged, payload, ct);

    public Task PaymentRecordedAsync(PaymentRecordedPayload payload, CancellationToken ct = default) =>
        hub.Clients.Group(HubGroups.Staff).SendAsync(HubEvents.PaymentRecorded, payload, ct);

    public Task TableStatusChangedAsync(object table, CancellationToken ct = default) =>
        hub.Clients.Group(HubGroups.Staff).SendAsync(HubEvents.TableStatusChanged, table, ct);

    public Task ProductAvailabilityChangedAsync(ProductAvailabilityChangedPayload payload, CancellationToken ct = default) =>
        hub.Clients.Groups(HubGroups.Staff, HubGroups.AllTables).SendAsync(HubEvents.ProductAvailabilityChanged, payload, ct);

    public Task WaiterCalledAsync(WaiterCalledPayload payload, CancellationToken ct = default) =>
        hub.Clients.Group(HubGroups.Staff).SendAsync(HubEvents.WaiterCalled, payload, ct);

    public Task PrintJobCreatedAsync(object printJob, CancellationToken ct = default) =>
        hub.Clients.Group(HubGroups.Printer).SendAsync(HubEvents.PrintJobCreated, printJob, ct);

    public Task PrintJobStatusChangedAsync(PrintJobStatusChangedPayload payload, CancellationToken ct = default) =>
        hub.Clients.Group(HubGroups.Staff).SendAsync(HubEvents.PrintJobStatusChanged, payload, ct);

    public Task SessionEndedAsync(int tableId, SessionEndedPayload payload, CancellationToken ct = default) =>
        hub.Clients.Group(HubGroups.Table(tableId)).SendAsync(HubEvents.SessionEnded, payload, ct);

    public Task PaymentCancelledAsync(PaymentCancelledPayload payload, CancellationToken ct = default) =>
        hub.Clients.Group(HubGroups.Staff).SendAsync(HubEvents.PaymentCancelled, payload, ct);
}
