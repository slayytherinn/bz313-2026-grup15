using Kroren.Api.Data.Conventions;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kroren.Api.Data.Configurations;

/// <summary>
/// Personel tablosunun (staff) kuralları: docs/CONTRACT.md Bölüm 3 ve Bölüm 2.1.
/// Kullanıcı adının biçimi ve parola uzunluğu (Bölüm 1.3) arka uç kodunda denetlenir.
/// Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public class StaffConfiguration : IEntityTypeConfiguration<Staff>
{
    private const string Table = "staff";

    // Kullanıcı adı en fazla 32 karakter (sözleşme Bölüm 1.3); ad soyad en fazla 100.
    private const int UsernameMaxLength = 32;
    private const int FullNameMaxLength = 100;
    
    public void Configure(EntityTypeBuilder<Staff> builder)
    {
        builder.Property(s => s.Username).HasMaxLength(UsernameMaxLength);
        builder.Property(s => s.FullName).HasMaxLength(FullNameMaxLength);

        // Giriş kullanıcı adıyla yapılır; iki "kasa1" olamaz.
        builder.HasIndex(s => s.Username)
            .IsUnique()
            .HasDatabaseName(DbNames.Unique(Table, "username"));

        builder.ToTable(t =>
        {
            // Rol yalnızca sözleşmedeki değerlerden biri olabilir (Bölüm 2.1).
            t.HasCheckConstraint(DbNames.Check(Table, "role"), $"role IN ({EnumSql.ValuesOf<StaffRole>()})");

            // Onay PIN'i yalnızca yöneticide olabilir (Bölüm 3; Bölüm 4, madde 38).
            t.HasCheckConstraint(DbNames.Check(Table, "approval_pin_manager"), "approval_pin_hash IS NULL OR role = 'Manager'");
        });
    }
}
