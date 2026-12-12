using Kroren.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kroren.Api.Data.Configurations;

/// <summary>
/// Gün sonu raporu tablosunun (daily_reports) kuralları: docs/CONTRACT.md Bölüm 3; Bölüm 4, madde 44–46.
/// Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public class DailyReportConfiguration : IEntityTypeConfiguration<DailyReport>
{
    public void Configure(EntityTypeBuilder<DailyReport> builder)
    {
        // Birincil anahtar iş günü: aynı gün iki kez kapatılamaz (madde 44).
        builder.HasKey(r => r.BusinessDate);

        builder.Property(r => r.Payload).HasColumnType("jsonb");

        // Günü kapatan yönetici. Personel silinmez; raporu olan personelin silinmesi engellenir.
        builder.HasOne(r => r.ClosedBy)
            .WithMany()
            .HasForeignKey(r => r.ClosedByStaffId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
