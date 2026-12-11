using Kroren.Api.Data.Conventions;
using Kroren.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kroren.Api.Data.Configurations;

/// <summary>
/// Sipariş satırı tablosunun (order_items) kuralları: docs/CONTRACT.md Bölüm 3 ve Bölüm 1.3.
/// Adedin üst sınırı (20) arka uç kodunda denetlenir. Satır silinmez; iptalde IsCancelled = true olur.
/// Sahibi: Kişi 2 (sipariş, ödeme, kayıt, fiş).
/// </summary>
public class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    private const string Table = "order_items";

    // Sipariş anındaki Türkçe ad; ürün adıyla aynı sınır (sözleşme Bölüm 1.3).
    private const int ProductNameMaxLength = 100;

    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.Property(i => i.ProductNameTr).HasMaxLength(ProductNameMaxLength);

        builder.HasOne(i => i.Order)
            .WithMany(o => o.Items)
            .HasForeignKey(i => i.OrderId)
            .OnDelete(DeleteBehavior.Restrict);

        // Satırın şu an yazılı olduğu adisyon; masa aktarmada değişir.
        builder.HasOne(i => i.Bill)
            .WithMany(b => b.Items)
            .HasForeignKey(i => i.BillId)
            .OnDelete(DeleteBehavior.Restrict);

        // Ürün silinmez (IsOnMenu kapatılır); geçmiş satırlar ürüne bağlı kalır.
        builder.HasOne(i => i.Product)
            .WithMany()
            .HasForeignKey(i => i.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        // Kısmi aktarmada bölünen kaynak satır.
        builder.HasOne(i => i.TransferredFrom)
            .WithMany()
            .HasForeignKey(i => i.TransferredFromItemId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint(DbNames.Check(Table, "unit_price_positive"), "unit_price > 0");
            t.HasCheckConstraint(DbNames.Check(Table, "quantity_positive"), "quantity > 0");

            // Satır kendi kendisinden aktarılmış olamaz.
            t.HasCheckConstraint(DbNames.Check(Table, "transferred_from_not_self"), "transferred_from_item_id <> id");
        });
    }
}
