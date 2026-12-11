using Kroren.Api.Data.Conventions;
using Kroren.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kroren.Api.Data.Configurations;

/// <summary>
/// Paket menü içeriği tablosunun (bundle_items) kuralları: docs/CONTRACT.md Bölüm 3 ve Bölüm 1.3.
/// "Paket olmalı / içindeki ürün paket olamaz / paket 2–10 ürün" kuralları başka satırlara baktığı için
/// arka uç kodunda denetlenir.
/// Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public class BundleItemConfiguration : IEntityTypeConfiguration<BundleItem>
{
    private const string Table = "bundle_items";

    // Paketteki her ürünün adedi 1–10 (sözleşme Bölüm 1.3).
    private const int MinQuantity = 1;
    private const int MaxQuantity = 10;
    
    public void Configure(EntityTypeBuilder<BundleItem> builder)
    {
        // Birleşik birincil anahtar: aynı ürün aynı pakette bir kez (adedi Quantity'de).
        builder.HasKey(b => new { b.BundleProductId, b.ProductId });

        // 1. ilişki: paketin kendisi. Product.BundleItems listesi bu ilişkinin öbür ucu.
        builder.HasOne(b => b.BundleProduct)
            .WithMany(p => p.BundleItems)
            .HasForeignKey(b => b.BundleProductId)
            .OnDelete(DeleteBehavior.Restrict);

        // 2. ilişki: paketin içindeki ürün. Ürün tarafında liste yok.
        builder.HasOne(b => b.Product)
            .WithMany()
            .HasForeignKey(b => b.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint(DbNames.Check(Table, "quantity"), $"quantity BETWEEN {MinQuantity} AND {MaxQuantity}");
            t.HasCheckConstraint(DbNames.Check(Table, "not_self"), "bundle_product_id <> product_id");
        });
    }
}
