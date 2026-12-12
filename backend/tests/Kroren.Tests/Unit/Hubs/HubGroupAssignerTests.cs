using System.Security.Claims;
using Kroren.Api.Hubs;
using Kroren.Api.Shared.Contract;

namespace Kroren.Tests.Unit.Hubs;

/// <summary>
/// HubGroupAssigner birim testleri.
/// CONTRACT.md Bölüm 7 grup tablosunun her satırı test edilir.
/// </summary>
public class HubGroupAssignerTests
{
    // ─── Yardımcı ────────────────────────────────────────────────────────────

    private static ClaimsPrincipal UserWithRole(string role, int? tableId = null)
    {
        var claims = new List<Claim> { new(ClaimTypes.Role, role) };
        if (tableId.HasValue)
            claims.Add(new Claim("table_id", tableId.Value.ToString()));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    // ─── Manager ─────────────────────────────────────────────────────────────

    [Fact(DisplayName = "H5 · Manager → staff grubuna eklenir")]
    [Trait("Hikaye", "H5")]
    [Trait("Kural", "B7")]
    public void GetGroups_Manager_ReturnsStaff()
    {
        // Verilen
        var user = UserWithRole(nameof(StaffRole.Manager));

        // Ne zaman
        var groups = HubGroupAssigner.GetGroups(user);

        // O zaman
        Assert.Equal([HubGroups.Staff], groups);
    }

    // ─── Cashier ─────────────────────────────────────────────────────────────

    [Fact(DisplayName = "H5 · Cashier → staff grubuna eklenir")]
    [Trait("Hikaye", "H5")]
    [Trait("Kural", "B7")]
    public void GetGroups_Cashier_ReturnsStaff()
    {
        // Verilen
        var user = UserWithRole(nameof(StaffRole.Cashier));

        // Ne zaman
        var groups = HubGroupAssigner.GetGroups(user);

        // O zaman
        Assert.Equal([HubGroups.Staff], groups);
    }

    // ─── Waiter ──────────────────────────────────────────────────────────────

    [Fact(DisplayName = "H5 · Waiter → staff grubuna eklenir")]
    [Trait("Hikaye", "H5")]
    [Trait("Kural", "B7")]
    public void GetGroups_Waiter_ReturnsStaff()
    {
        // Verilen
        var user = UserWithRole(nameof(StaffRole.Waiter));

        // Ne zaman
        var groups = HubGroupAssigner.GetGroups(user);

        // O zaman
        Assert.Equal([HubGroups.Staff], groups);
    }

    // ─── Printer ─────────────────────────────────────────────────────────────

    [Fact(DisplayName = "H5 · Printer → printer grubuna eklenir")]
    [Trait("Hikaye", "H5")]
    [Trait("Kural", "B7")]
    public void GetGroups_Printer_ReturnsPrinter()
    {
        // Verilen
        var user = UserWithRole(nameof(StaffRole.Printer));

        // Ne zaman
        var groups = HubGroupAssigner.GetGroups(user);

        // O zaman
        Assert.Equal([HubGroups.Printer], groups);
    }

    // ─── TableSession ─────────────────────────────────────────────────────────

    [Fact(DisplayName = "H5 · TableSession → table-7 ve tables grubuna eklenir")]
    [Trait("Hikaye", "H5")]
    [Trait("Kural", "B7")]
    public void GetGroups_TableSession_ReturnsTableAndAllTables()
    {
        // Verilen
        var user = UserWithRole("TableSession", tableId: 7);

        // Ne zaman
        var groups = HubGroupAssigner.GetGroups(user);

        // O zaman
        Assert.Contains(HubGroups.Table(7), groups);
        Assert.Contains(HubGroups.AllTables, groups);
        Assert.Equal(2, groups.Count);
    }

    [Fact(DisplayName = "H5 · TableSession table_id claim'i yoksa boş liste döner")]
    [Trait("Hikaye", "H5")]
    [Trait("Kural", "B7")]
    public void GetGroups_TableSessionWithoutTableId_ReturnsEmpty()
    {
        // Verilen — table_id claim'i yok
        var user = UserWithRole("TableSession", tableId: null);

        // Ne zaman
        var groups = HubGroupAssigner.GetGroups(user);

        // O zaman
        Assert.Empty(groups);
    }

    // ─── Tanınmayan rol ───────────────────────────────────────────────────────

    [Fact(DisplayName = "H5 · Tanınmayan rol → boş liste döner (bağlantı reddedilmeli)")]
    [Trait("Hikaye", "H5")]
    [Trait("Kural", "B7")]
    public void GetGroups_UnknownRole_ReturnsEmpty()
    {
        // Verilen
        var user = UserWithRole("BilinmeyenRol");

        // Ne zaman
        var groups = HubGroupAssigner.GetGroups(user);

        // O zaman
        Assert.Empty(groups);
    }

    [Fact(DisplayName = "H5 · Rol claim'i yoksa boş liste döner")]
    [Trait("Hikaye", "H5")]
    [Trait("Kural", "B7")]
    public void GetGroups_NoRoleClaim_ReturnsEmpty()
    {
        // Verilen — hiç claim yok
        var user = new ClaimsPrincipal(new ClaimsIdentity([], "test"));

        // Ne zaman
        var groups = HubGroupAssigner.GetGroups(user);

        // O zaman
        Assert.Empty(groups);
    }

    // ─── Grup adları sabitten gelir ───────────────────────────────────────────

    [Fact(DisplayName = "H5 · table-{id} grubu HubGroups.Table() sabitinden üretilir")]
    [Trait("Hikaye", "H5")]
    [Trait("Kural", "B7")]
    public void GetGroups_TableSession_GroupNameMatchesConstant()
    {
        // Verilen
        var user = UserWithRole("TableSession", tableId: 42);

        // Ne zaman
        var groups = HubGroupAssigner.GetGroups(user);

        // O zaman — sabitten üretilen adla birebir aynı olmalı
        Assert.Contains(HubGroups.Table(42), groups);
        Assert.DoesNotContain("table-7", groups); // başka masa karışmamalı
    }
}
