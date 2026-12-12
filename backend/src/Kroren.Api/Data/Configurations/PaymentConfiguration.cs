using Kroren.Api.Data.Conventions;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kroren.Api.Data.Configurations;

/// <summary>
/// Ödeme tablosunun (payments) kuralları: docs/CONTRACT.md Bölüm 3 ve Bölüm 4, madde 36–37.
/// İptal nedeninin en az 3 karakter olması ve iş günü kuralı arka uç kodunda denetlenir.
/// Sahibi: Kişi 2 (sipariş, ödeme, kayıt, fiş).
/// </summary>
public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    private const string Table = "payments";

    private const int IdempotencyKeyMaxLength = 64;
    private const int CancelReasonMaxLength = 200;

    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.Property(p => p.IdempotencyKey).HasMaxLength(IdempotencyKeyMaxLength);
        builder.Property(p => p.CancelReason).HasMaxLength(CancelReasonMaxLength);

        builder.HasOne(p => p.Bill)
            .WithMany(b => b.Payments)
            .HasForeignKey(p => p.BillId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(p => p.RecordedBy)
            .WithMany()
            .HasForeignKey(p => p.RecordedByStaffId)
            .OnDelete(DeleteBehavior.Restrict);

        // Düzeltmeyle girilen ödeme, düzeltilen eski ödemeyi gösterir.
        builder.HasOne(p => p.CorrectedFrom)
            .WithMany()
            .HasForeignKey(p => p.CorrectedFromPaymentId)
            .OnDelete(DeleteBehavior.Restrict);

        // İptali başlatan personel ve PIN'iyle onaylayan yönetici (yönetici kendisi iptal ettiyse aynı kişi).
        builder.HasOne(p => p.CancelledBy)
            .WithMany()
            .HasForeignKey(p => p.CancelledByStaffId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.CancelApprovedBy)
            .WithMany()
            .HasForeignKey(p => p.CancelApprovedByStaffId)
            .OnDelete(DeleteBehavior.Restrict);

        // Aynı ödeme isteği iki kez gelirse yalnızca biri yazılır (Bölüm 4, madde 12).
        // PostgreSQL boş anahtarları birbirinden farklı saydığı için anahtarsız ödemeler birikebilir.
        builder.HasIndex(p => p.IdempotencyKey)
            .IsUnique()
            .HasDatabaseName(DbNames.Unique(Table, "idempotency_key"));

        // Gün sonu raporu: nakit ve kart toplamı zamana göre.
        builder.HasIndex(p => p.RecordedAt)
            .HasDatabaseName(DbNames.Index(Table, "recorded_at"));

        builder.ToTable(t =>
        {
            t.HasCheckConstraint(DbNames.Check(Table, "method"), $"method IN ({EnumSql.ValuesOf<PaymentMethod>()})");
            t.HasCheckConstraint(DbNames.Check(Table, "amount_positive"), "amount > 0");

            // Dört iptal alanı ya hep dolu ya hep boş.
            t.HasCheckConstraint(DbNames.Check(Table, "cancel_fields"),
                "(cancelled_at IS NULL) = (cancelled_by_staff_id IS NULL) AND " +
                "(cancelled_at IS NULL) = (cancel_approved_by_staff_id IS NULL) AND " +
                "(cancelled_at IS NULL) = (cancel_reason IS NULL)");

            // Bir ödeme kendisini düzeltemez.
            t.HasCheckConstraint(DbNames.Check(Table, "corrected_from_not_self"), "corrected_from_payment_id <> id");
        });
    }
}
