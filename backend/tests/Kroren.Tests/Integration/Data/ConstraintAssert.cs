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
    
    /// <summary>
    /// EF Core'u atlayıp doğrudan SQL ile yazılan kayıt için (ör. tr anahtarı hiç olmayan JSON).
    /// </summary>
    public static async Task SqlRejectedByAsync(DbContext db, FormattableString sql, string constraintName)
    {
        var postgres = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlAsync(sql));
        Assert.Equal(constraintName, postgres.ConstraintName);
    }
}
