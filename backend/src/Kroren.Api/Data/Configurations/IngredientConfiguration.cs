using Kroren.Api.Data.Conventions;
using Kroren.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kroren.Api.Data.Configurations;

/// <summary>
/// Malzeme tablosunun (ingredients) kuralları: docs/CONTRACT.md Bölüm 3.
/// Malzeme silinmez, IsActive = false yapılır (geçmiş siparişlerin "çıkarılan malzeme" kayıtları bozulmasın).
/// Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public class IngredientConfiguration : IEntityTypeConfiguration<Ingredient>
{
    private const string Table = "ingredients";

    public void Configure(EntityTypeBuilder<Ingredient> builder)
    {
        // Her malzeme bir ürüne ait ("Mercimek Çorbası"nın limonu).
        builder.HasOne(i => i.Product)
            .WithMany(p => p.Ingredients)
            .HasForeignKey(i => i.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint(DbNames.Check(Table, "name_tr"), LocalizedTextSql.TurkishRequired("name"));
        });
    }
}
