using Kroren.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kroren.Api.Data.Configurations;

/// <summary>
/// Çıkarılan malzeme tablosunun (order_item_removed_ingredients) kuralları: docs/CONTRACT.md Bölüm 3.
/// "Limonsuz Mercimek" bilgisi buradadır. Birleşik birincil anahtar aynı malzemenin bir satırda iki kez yazılmasını engeller.
/// Sahibi: Kişi 2 (sipariş, ödeme, kayıt, fiş).
/// </summary>
public class OrderItemRemovedIngredientConfiguration : IEntityTypeConfiguration<OrderItemRemovedIngredient>
{
    public void Configure(EntityTypeBuilder<OrderItemRemovedIngredient> builder)
    {
        builder.HasKey(r => new { r.OrderItemId, r.IngredientId });

        builder.HasOne(r => r.OrderItem)
            .WithMany(i => i.RemovedIngredients)
            .HasForeignKey(r => r.OrderItemId)
            .OnDelete(DeleteBehavior.Restrict);

        // Malzeme silinmez (IsActive kapatılır).
        builder.HasOne(r => r.Ingredient)
            .WithMany()
            .HasForeignKey(r => r.IngredientId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
