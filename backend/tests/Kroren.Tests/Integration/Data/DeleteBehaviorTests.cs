using Kroren.Api.Data;
using Kroren.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// "Silme yok" kuralı (Data/README.md, İlişkiler): veritabanındaki bütün yabancı anahtarlar ON DELETE RESTRICT.
/// Bütün tabloları tarar; yeni eklenen tablolar da kendiliğinden kapsanır.
/// </summary>
public class DeleteBehaviorTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    [Fact(DisplayName = "B1-Silme · Veritabanında RESTRICT olmayan (zincirleme silmeli) yabancı anahtar yoktur")]
    [Trait("Kural", "B1-Silme"), Trait("Tur", "Entegrasyon")]
    public async Task AllForeignKeys_AreRestrict()
    {
        // Verilen: migration'larla kurulmuş veritabanı
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Ne zaman: PostgreSQL kataloğundaki yabancı anahtarlara bakılınca
        // (contype 'f' = yabancı anahtar; confdeltype 'r' = ON DELETE RESTRICT)
        var foreignKeys = await db.Database
            .SqlQuery<string>($"SELECT conname AS \"Value\" FROM pg_constraint WHERE contype = 'f' AND connamespace = 'public'::regnamespace")
            .ToListAsync();
        var notRestrict = await db.Database
            .SqlQuery<string>($"SELECT conname AS \"Value\" FROM pg_constraint WHERE contype = 'f' AND connamespace = 'public'::regnamespace AND confdeltype <> 'r'")
            .ToListAsync();

        // O zaman: yabancı anahtar vardır ve hepsi RESTRICT'tir
        Assert.NotEmpty(foreignKeys);
        Assert.Empty(notRestrict);
    }
}