using System.Security.Claims;
using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Hubs;

/// <summary>
/// Token'daki role göre hangi hub gruplarına ekleneceğini belirler.
/// Veritabanı ve SignalR bağımlılığı yoktur; doğrudan test edilebilir.
/// CONTRACT.md Bölüm 7, grup tablosu.
/// </summary>
public static class HubGroupAssigner
{
    /// <summary>
    /// Verilen ClaimsPrincipal'e göre katılınacak grup adlarını döner.
    /// Tanınmayan veya eksik rol için boş liste döner (bağlantı reddedilmeli).
    /// </summary>
    public static IReadOnlyList<string> GetGroups(ClaimsPrincipal user)
    {
        var role = user.FindFirstValue(ClaimTypes.Role);

        return role switch
        {
            nameof(StaffRole.Manager) or
            nameof(StaffRole.Cashier) or
            nameof(StaffRole.Waiter) => [HubGroups.Staff],

            nameof(StaffRole.Printer) => [HubGroups.Printer],

            // Masa oturumu: table-{tableId} ve tables
            "TableSession" => GetTableSessionGroups(user),

            _ => []
        };
    }

    private static IReadOnlyList<string> GetTableSessionGroups(ClaimsPrincipal user)
    {
        var tableIdClaim = user.FindFirstValue("table_id");

        if (!int.TryParse(tableIdClaim, out var tableId))
            return [];

        return [HubGroups.Table(tableId), HubGroups.AllTables];
    }
}
