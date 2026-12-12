using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Kroren.Api.Hubs;

/// <summary>
/// Anlık bildirim merkezi: /hubs/restaurant
/// Sahibi: D · Haberleşme ve donanım
/// Olaylar ve gruplar: docs/CONTRACT.md Bölüm 7 (adlar Shared/Contract/HubEvents.cs içinde).
/// İstemciler hub'a olay göndermez; sunucu, REST işlemlerinin sonucunu olay olarak yayınlar.
/// </summary>
[Authorize]
public class RestaurantHub(TableSessionValidator sessionValidator) : Hub
{
    /// <summary>
    /// Bağlantı kurulunca:
    /// 1. Token'daki role göre ilgili gruplara ekler (CONTRACT.md Bölüm 7).
    /// 2. TableSession rolündeyse oturumun iptal edilmediğini kontrol eder;
    ///    iptal edilmişse bağlantıyı kapatır (CONTRACT.md Bölüm 4, madde 19).
    /// </summary>
    public override async Task OnConnectedAsync()
    {
        var groups = HubGroupAssigner.GetGroups(Context.User!);

        if (groups.Count == 0)
        {
            Context.Abort();
            return;
        }

        if (!await sessionValidator.IsValidAsync(Context.User!))
        {
            Context.Abort();
            return;
        }

        foreach (var group in groups)
            await Groups.AddToGroupAsync(Context.ConnectionId, group);

        await base.OnConnectedAsync();
    }
}
