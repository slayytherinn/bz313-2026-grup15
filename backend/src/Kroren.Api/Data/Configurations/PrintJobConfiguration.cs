using Kroren.Api.Data.Conventions;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kroren.Api.Data.Configurations;

/// <summary>
/// Fiş işi tablosunun (print_jobs) kuralları: docs/CONTRACT.md Bölüm 3 ve Bölüm 8.
/// Aynı fiş işinin en fazla bir kez basılması fiş programının ve arka ucun işidir (Bölüm 4, madde 11).
/// Sahibi: Kişi 2 (sipariş, ödeme, kayıt, fiş).
/// </summary>
public class PrintJobConfiguration : IEntityTypeConfiguration<PrintJob>
{
    private const string Table = "print_jobs";

    private const int LastErrorMaxLength = 500;

    public void Configure(EntityTypeBuilder<PrintJob> builder)
    {
        builder.Property(j => j.LastError).HasMaxLength(LastErrorMaxLength);

        // Aktarma fişi birden çok siparişe ait olduğu için siparişe bağlanmaz.
        builder.HasOne(j => j.Order)
            .WithMany()
            .HasForeignKey(j => j.OrderId)
            .OnDelete(DeleteBehavior.Restrict);

        // Fiş programının bekleyen işleri alması.
        builder.HasIndex(j => j.Status)
            .HasDatabaseName(DbNames.Index(Table, "status"));

        builder.ToTable(t =>
        {
            t.HasCheckConstraint(DbNames.Check(Table, "type"), $"type IN ({EnumSql.ValuesOf<PrintJobType>()})");
            t.HasCheckConstraint(DbNames.Check(Table, "status"), $"status IN ({EnumSql.ValuesOf<PrintJobStatus>()})");

            // Aktarma fişinin siparişi yok, diğer fişlerin var.
            t.HasCheckConstraint(DbNames.Check(Table, "type_order_id"), "(type = 'Transfer') = (order_id IS NULL)");

            // Basılmış fişin basılma zamanı dolu, diğerlerininki boş.
            t.HasCheckConstraint(DbNames.Check(Table, "status_printed_at"), "(status = 'Printed') = (printed_at IS NOT NULL)");

            t.HasCheckConstraint(DbNames.Check(Table, "attempts_non_negative"), "attempts >= 0");
        });
    }
}
