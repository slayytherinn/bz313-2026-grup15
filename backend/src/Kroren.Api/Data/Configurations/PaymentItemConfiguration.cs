using Kroren.Api.Data.Conventions;
using Kroren.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kroren.Api.Data.Configurations;

/// <summary>
/// Ödenen ürünler tablosunun (payment_items) kuralları: docs/CONTRACT.md Bölüm 3 ve Bölüm 4, madde 40–41.
/// Satırın bu adisyonda, onaylanmış ve ödenmemiş adedinin yeterli olması başka satırlara baktığı için kodda denetlenir.
/// Sahibi: Kişi 2 (sipariş, ödeme, kayıt, fiş).
/// </summary>
public class PaymentItemConfiguration : IEntityTypeConfiguration<PaymentItem>
{
    private const string Table = "payment_items";

    public void Configure(EntityTypeBuilder<PaymentItem> builder)
    {
        builder.HasKey(i => new { i.PaymentId, i.OrderItemId });

        builder.HasOne(i => i.Payment)
            .WithMany(p => p.Items)
            .HasForeignKey(i => i.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(i => i.OrderItem)
            .WithMany()
            .HasForeignKey(i => i.OrderItemId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
            t.HasCheckConstraint(DbNames.Check(Table, "quantity_positive"), "quantity > 0"));
    }
}
