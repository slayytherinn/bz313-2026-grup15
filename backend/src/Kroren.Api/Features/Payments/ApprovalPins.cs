using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Payments;

/// <summary>
/// Yönetici onay PIN'inin doğrulanması (CONTRACT Bölüm 4, madde 38).
/// PIN, parola gibi IPasswordHasher&lt;Staff&gt; ile özetlenir; PIN'i belirleyen uç nokta da aynı özetleyiciyi kullanmalıdır.
/// </summary>
public static class ApprovalPins
{
    /// <summary>
    /// PIN'i hangi aktif yöneticinin onay PIN'iyle eşleşiyorsa o yöneticinin numarasını döner; eşleşme yoksa null.
    /// Yanlış denemede bekleme yoktur ve yanlış denemeler kaydedilmez.
    /// </summary>
    public static async Task<int?> FindApproverAsync(
        AppDbContext db, IPasswordHasher<Staff> hasher, string? pin, CancellationToken ct)
    {
        if (!PaymentCancelRules.IsWellFormedPin(pin))
            return null;

        var managers = await db.Staff
            .AsNoTracking()
            .Where(s => s.Role == StaffRole.Manager && s.IsActive && s.ApprovalPinHash != null)
            .ToListAsync(ct);

        foreach (var manager in managers)
        {
            if (hasher.VerifyHashedPassword(manager, manager.ApprovalPinHash!, pin!) != PasswordVerificationResult.Failed)
                return manager.Id;
        }
        return null;
    }
}
