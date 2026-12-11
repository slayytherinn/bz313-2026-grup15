using Kroren.Api.Data.Conventions;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kroren.Api.Data.Configurations;

/// <summary>
/// Masa oturumu tablosunun (table_sessions) kuralları: docs/CONTRACT.md Bölüm 3; Bölüm 4, madde 15 ve 19.
/// Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public class TableSessionConfiguration : IEntityTypeConfiguration<TableSession>
{
    private const string Table = "table_sessions";

    public void Configure(EntityTypeBuilder<TableSession> builder)
    {
        // Her oturum bir masaya ait. Masa silinmez.
        builder.HasOne(s => s.Table)
            .WithMany()
            .HasForeignKey(s => s.TableId)
            .OnDelete(DeleteBehavior.Restrict);

        // Masanın açık oturumlarını hızlı bulmak için (adisyon kapanınca hepsi iptal edilir, madde 19).
         var openSessionsIndex = DbNames.Index(Table, "table_id", "open");
        builder.HasIndex(s => s.TableId, openSessionsIndex)
            .HasFilter("revoked_at IS NULL")
            .HasDatabaseName(openSessionsIndex);

        builder.ToTable(t =>
        {
            // İptal zamanı ve iptal nedeni birlikte dolu ya da birlikte boş.
            t.HasCheckConstraint(DbNames.Check(Table, "revoked"), "(revoked_at IS NULL) = (revoke_reason IS NULL)");

            // İptal nedeni yalnızca sözleşmedeki değerlerden biri (Bölüm 2.3, SessionEndReason).
            t.HasCheckConstraint(DbNames.Check(Table, "revoke_reason"), $"revoke_reason IN ({EnumSql.ValuesOf<SessionEndReason>()})");
        });
    }
}