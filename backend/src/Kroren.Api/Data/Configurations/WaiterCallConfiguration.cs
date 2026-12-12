using Kroren.Api.Data.Conventions;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kroren.Api.Data.Configurations;

/// <summary>
/// Garson çağrısı tablosunun (waiter_calls) kuralları: docs/CONTRACT.md Bölüm 3 (Could).
/// Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public class WaiterCallConfiguration : IEntityTypeConfiguration<WaiterCall>
{
    private const string Table = "waiter_calls";

    public void Configure(EntityTypeBuilder<WaiterCall> builder)
    {
        builder.HasOne(c => c.Table)
            .WithMany()
            .HasForeignKey(c => c.TableId)
            .OnDelete(DeleteBehavior.Restrict);

        // Çağrıyı kapatan personel (boş olabilir: çağrı açıkken).
        builder.HasOne(c => c.ClosedBy)
            .WithMany()
            .HasForeignKey(c => c.ClosedByStaffId)
            .OnDelete(DeleteBehavior.Restrict);

        // Bir masada en fazla bir açık çağrı; kapanmış çağrılar birikebilir.
        var openCallIndex = DbNames.Unique(Table, "table", "open");
        builder.HasIndex(c => c.TableId, openCallIndex)
            .IsUnique()
            .HasFilter("status = 'Open'")
            .HasDatabaseName(openCallIndex);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint(DbNames.Check(Table, "status"), $"status IN ({EnumSql.ValuesOf<WaiterCallStatus>()})");

            // Kapanmış çağrının kapanış zamanı dolu, açık çağrınınki boş.
            t.HasCheckConstraint(DbNames.Check(Table, "status_closed_at"), "(status = 'Closed') = (closed_at IS NOT NULL)");
        });
    }
}
