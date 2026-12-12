using Kroren.Api.Data.Conventions;
using Kroren.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kroren.Api.Data.Configurations;

/// <summary>
/// Masa tablosunun (dining_tables) kuralları: docs/CONTRACT.md Bölüm 3 ve Bölüm 1.3.
/// Masa numarasının üst sınırı (999) burada değil, arka uç kodunda denetlenir.
/// Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public class DiningTableConfiguration : IEntityTypeConfiguration<DiningTable>
{
    private const string Table = "dining_tables";

    // QR anahtarı uzunluğu: en az 22 karakter (sözleşme Bölüm 3), en fazla 64 (varchar(64)).
    private const int QrKeyMinLength = 22;
    private const int QrKeyMaxLength = 64;

    public void Configure(EntityTypeBuilder<DiningTable> builder)
    {
        // QR anahtarı en fazla 64 karakter: varchar(64).
        builder.Property(t => t.QrKey).HasMaxLength(QrKeyMaxLength);

        // İki "Masa 7" olamaz.
        builder.HasIndex(t => t.No)
            .IsUnique()
            .HasDatabaseName(DbNames.Unique(Table, "no"));

        // Bir QR iki masayı açamaz.
        builder.HasIndex(t => t.QrKey)
            .IsUnique()
            .HasDatabaseName(DbNames.Unique(Table, "qr_key"));

        builder.ToTable(t =>
        {
            // Masa numarası sıfırdan büyük.
            t.HasCheckConstraint(DbNames.Check(Table, "no_positive"), "no > 0");

            // QR anahtarı en az 22 karakter (tahmin edilemezliği arka uç sağlar).
            t.HasCheckConstraint(DbNames.Check(Table, "qr_key_length"), $"length(qr_key) >= {QrKeyMinLength}");
        });
    }
}
