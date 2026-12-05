using Microsoft.AspNetCore.SignalR;

namespace Kroren.Api.Hubs;

/// <summary>
/// Anlık bildirim merkezi: /hubs/restaurant
/// Sahibi: D · Haberleşme ve donanım
/// Olaylar ve gruplar: docs/CONTRACT.md Bölüm 7 (adlar Shared/Contract/HubEvents.cs içinde).
/// İstemciler hub'a olay göndermez; sunucu, REST işlemlerinin sonucunu olay olarak yayınlar.
/// </summary>
public class RestaurantHub : Hub
{
}
