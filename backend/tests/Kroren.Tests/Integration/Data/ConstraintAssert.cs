using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// Kısıt testleri için ortak kontrol: kayıt veritabanı tarafından reddedilmeli
/// ve hata beklenen kuraldan (ck_ / ux_ / pk_ adı) gelmeli (Data/README.md).
/// </summary>
internal static class ConstraintAssert
{
    public static async Task RejectedByAsync(DbContext db, string constraintName)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var postgres = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(constraintName, postgres.ConstraintName);
    }
}