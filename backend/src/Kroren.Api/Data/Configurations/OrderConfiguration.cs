using Kroren.Api.Data.Conventions;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kroren.Api.Data.Configurations;

/// <summary>
/// Sipariş tablosunun (orders) kuralları: docs/CONTRACT.md Bölüm 3 ve Bölüm 1.3.
/// Ret nedeninin en az 3 karakter olması arka uç kodunda denetlenir; iptal nedeni değişiklik kaydına yazılır.
/// Sahibi: Kişi 2 (sipariş, ödeme, kayıt, fiş).
/// </summary>
public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    private const string Table = "orders";

    // Müşteri notu ve ret nedeni en fazla 200 karakter (sözleşme Bölüm 1.3).
    private const int NoteMaxLength = 200;
    private const int IdempotencyKeyMaxLength = 64;

    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.Property(o => o.CustomerNote).HasMaxLength(NoteMaxLength);
        builder.Property(o => o.RejectReason).HasMaxLength(NoteMaxLength);
        builder.Property(o => o.IdempotencyKey).HasMaxLength(IdempotencyKeyMaxLength);

        // Sipariş anındaki adisyon; masa aktarmada değişmez.
        builder.HasOne(o => o.Bill)
            .WithMany(b => b.Orders)
            .HasForeignKey(o => o.BillId)
            .OnDelete(DeleteBehavior.Restrict);

        // Onaylayan ya da reddeden personel (müşterinin gönderdiği siparişte boş).
        builder.HasOne(o => o.DecidedBy)
            .WithMany()
            .HasForeignKey(o => o.DecidedByStaffId)
            .OnDelete(DeleteBehavior.Restrict);

        // İptal eden personel (yalnızca Cancelled siparişte dolu).
        builder.HasOne(o => o.CancelledBy)
            .WithMany()
            .HasForeignKey(o => o.CancelledByStaffId)
            .OnDelete(DeleteBehavior.Restrict);

        // Aynı sipariş isteği iki kez gelirse yalnızca biri yazılır (Bölüm 4).
        builder.HasIndex(o => o.IdempotencyKey)
            .IsUnique()
            .HasDatabaseName(DbNames.Unique(Table, "idempotency_key"));

        // Adisyon ekranı ve masa durumu: adisyonun siparişleri duruma göre.
        builder.HasIndex(o => new { o.BillId, o.Status })
            .HasDatabaseName(DbNames.Index(Table, "bill_id", "status"));

        // Gün sonu raporu: onaylanan ve iptal edilen siparişler zamana göre.
        builder.HasIndex(o => o.DecidedAt)
            .HasDatabaseName(DbNames.Index(Table, "decided_at"));
        builder.HasIndex(o => o.CancelledAt)
            .HasDatabaseName(DbNames.Index(Table, "cancelled_at"));

        builder.ToTable(t =>
        {
            t.HasCheckConstraint(DbNames.Check(Table, "status"), $"status IN ({EnumSql.ValuesOf<OrderStatus>()})");

            // Karar verilmemiş siparişin karar zamanı yok, verilmişin var. İptalde karar zamanı değişmez.
            t.HasCheckConstraint(DbNames.Check(Table, "status_decided_at"), "(status = 'PendingApproval') = (decided_at IS NULL)");

            // Karar zamanı ve karar veren birlikte dolu ya da birlikte boş (onay ve ret yalnızca personel tarafından yapılır).
            t.HasCheckConstraint(DbNames.Check(Table, "decided_by"), "(decided_at IS NULL) = (decided_by_staff_id IS NULL)");

            // Ret nedeni yalnızca reddedilmiş siparişte dolu.
            t.HasCheckConstraint(DbNames.Check(Table, "status_reject_reason"), "(status = 'Rejected') = (reject_reason IS NOT NULL)");

            // İptal zamanı yalnızca iptal edilmiş siparişte dolu (sözleşme 0.6).
            t.HasCheckConstraint(DbNames.Check(Table, "status_cancelled_at"), "(status = 'Cancelled') = (cancelled_at IS NOT NULL)");

            // İptal zamanı ve iptal eden birlikte dolu ya da birlikte boş.
            t.HasCheckConstraint(DbNames.Check(Table, "cancelled_by"), "(cancelled_at IS NULL) = (cancelled_by_staff_id IS NULL)");
        });
    }
}
