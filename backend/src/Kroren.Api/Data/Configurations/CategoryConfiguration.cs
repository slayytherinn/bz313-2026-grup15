using Kroren.Api.Data.Conventions;
using Kroren.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kroren.Api.Data.Configurations;

/// <summary>
/// Kategori tablosunun (categories) kuralları: docs/CONTRACT.md Bölüm 3 ve Bölüm 1.3.
/// Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    private const string Table = "categories";

    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable(t =>
        {
            // Çok dilli adda Türkçe zorunlu (Bölüm 1, "Çok dilli metin").
            t.HasCheckConstraint(DbNames.Check(Table, "name_tr"), LocalizedTextSql.TurkishRequired("name"));
        });
    }
}
