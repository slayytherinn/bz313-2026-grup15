using Kroren.Api.Data.Conventions;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kroren.Api.Data.Configurations;

/// <summary>
/// Değişiklik kaydı tablosunun (audit_logs) kuralları: docs/CONTRACT.md Bölüm 3 ve Bölüm 4, madde 13.
/// Kayıtlar yalnızca eklenir; uygulama bu tabloda güncelleme ve silme yapmaz.
/// Sahibi: Kişi 2 (sipariş, ödeme, kayıt, fiş).
/// </summary>
public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    private const string Table = "audit_logs";

    private const int EntityTypeMaxLength = 50;
    private const int NoteMaxLength = 500;

    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.Property(a => a.EntityType).HasMaxLength(EntityTypeMaxLength);
        builder.Property(a => a.Note).HasMaxLength(NoteMaxLength);

        // İşlemi yapan personel.
        builder.HasOne(a => a.Staff)
            .WithMany()
            .HasForeignKey(a => a.StaffId)
            .OnDelete(DeleteBehavior.Restrict);

        // Siparişin değişiklik geçmişi (GET /api/orders/{id}/history).
        builder.HasIndex(a => new { a.EntityType, a.EntityId })
            .HasDatabaseName(DbNames.Index(Table, "entity_type", "entity_id"));

        builder.ToTable(t =>
            t.HasCheckConstraint(DbNames.Check(Table, "action"), $"action IN ({EnumSql.ValuesOf<AuditAction>()})"));
    }
}
