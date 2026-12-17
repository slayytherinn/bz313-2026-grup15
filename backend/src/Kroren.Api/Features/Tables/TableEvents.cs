using Kroren.Api.Data;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Tables;

/// <summary>
/// TableStatusChanged olayı (CONTRACT Bölüm 7.1): masanın durumu, toplamı ya da kalanı değişince Table nesnesi
/// yayınlanır. Kayıttan sonra çağrılır; gönderilemezse işlem geri alınmaz, yalnızca günlüğe yazılır.
/// </summary>
public static class TableEvents
{
    public static async Task PublishAsync(
        AppDbContext db, IRestaurantNotifier notifier, ILoggerFactory loggers, IEnumerable<int> tableIds, CancellationToken ct)
    {
        foreach (var tableId in tableIds.Distinct())
        {
            try
            {
                var table = (await TableMapper.LoadAsync(db, includeInactive: true, ct, tableId)).SingleOrDefault();
                if (table is not null)
                    await notifier.TableStatusChangedAsync(table, ct);
            }
            catch (Exception ex)
            {
                loggers.CreateLogger("Kroren.Tables").LogWarning(ex, "Masa {TableId} için TableStatusChanged gönderilemedi.", tableId);
            }
        }
    }

    /// <summary>Verilen adisyonların masaları için.</summary>
    public static async Task PublishForBillsAsync(
        AppDbContext db, IRestaurantNotifier notifier, ILoggerFactory loggers, IEnumerable<int> billIds, CancellationToken ct)
    {
        var ids = billIds.Distinct().ToList();
        var tableIds = await db.Bills.AsNoTracking().Where(b => ids.Contains(b.Id)).Select(b => b.TableId).ToListAsync(ct);
        await PublishAsync(db, notifier, loggers, tableIds, ct);
    }
}
