using Kroren.Api.Data.Conventions;
using Kroren.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kroren.Api.Data.Configurations;

/// <summary>
/// Ürün tablosunun (products) kuralları: docs/CONTRACT.md Bölüm 3 ve Bölüm 1.3.
/// Fiyatın üst sınırı (99.999,99) arka uç kodunda denetlenir.
/// Bool alanlara veritabanı varsayılanı verilmez: HasDefaultValue(true) ile EF Core false değerini göndermez.
/// Yeni ürünün menüde başlaması C# sınıfındaki IsOnMenu = true ile sağlanır.
/// Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    private const string Table = "products";

    public void Configure(EntityTypeBuilder<Product> builder)
    {
        // Her ürün bir kategoride. Kategori silinmez; ürünü olan kategorinin silinmesi engellenir.
        builder.HasOne(p => p.Category)
            .WithMany(c => c.Products)
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint(DbNames.Check(Table, "name_tr"), LocalizedTextSql.TurkishRequired("name"));
            t.HasCheckConstraint(DbNames.Check(Table, "price_positive"), "price > 0");
        });
    }
}
