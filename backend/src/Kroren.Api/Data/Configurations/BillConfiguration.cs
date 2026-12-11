using Kroren.Api.Data.Conventions;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kroren.Api.Data.Configurations;

/// <summary>
/// Adisyon tablosunun (bills) kuralları: docs/CONTRACT.md Bölüm 3.
/// Toplam, ödenen ve kalan saklanmaz (Bölüm 4); bu yüzden tabloda tutar sütunu yoktur.
/// Sahibi: Kişi 2 (sipariş, ödeme, kayıt, fiş).
/// </summary>
public class BillConfiguration : IEntityTypeConfiguration<Bill>
{
    private const string Table = "bills";

    public void Configure(EntityTypeBuilder<Bill> builder)
    {
        // Her adisyon bir masaya ait. Masa silinmez.
        builder.HasOne(b => b.Table)
            .WithMany()
            .HasForeignKey(b => b.TableId)
            .OnDelete(DeleteBehavior.Restrict);

        // Ödeme tablosu ayrı görevde (#61, PR 2b) kurulur. O görev bu satırı kaldırır;
        // o zamana kadar EF Core bu listeyi izleyip payments tablosunu bu migration'a katmaz.
        builder.Ignore(b => b.Payments);

        // Bir masada aynı anda en fazla bir açık adisyon; kapanmış adisyonlar birikebilir.
        // Aynı anda gelen iki ilk siparişten ikincisi bu indekse takılır (PostgreSQL 23505).
        var openBillIndex = DbNames.Unique(Table, "table", "open");
        builder.HasIndex(b => b.TableId, openBillIndex)
            .IsUnique()
            .HasFilter("status = 'Open'")
            .HasDatabaseName(openBillIndex);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint(DbNames.Check(Table, "status"), $"status IN ({EnumSql.ValuesOf<BillStatus>()})");

            // Kapanmış adisyonun kapanış zamanı dolu, açık adisyonunki boş (yeniden açılınca boşaltılır).
            t.HasCheckConstraint(DbNames.Check(Table, "status_closed_at"), "(status = 'Closed') = (closed_at IS NOT NULL)");
        });
    }
}
