using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Tests.Unit.Data;

/// <summary>
/// Yalnızca testler için: AppDbContext'in ortak kurallarını (snake_case, enum'ların metin olarak
/// saklanması, çok dilli metin, para) birkaç gerçek varlıkla denetler.
/// AppDbContext henüz DbSet içermediği için (her veri PR'ı kendi DbSet'ini ekler) bu sınıf gerekir.
/// </summary>
public sealed class ConventionsTestDbContext(DbContextOptions<AppDbContext> options) : AppDbContext(options)
{
    public DbSet<TableSession> TableSessions => Set<TableSession>();

    public static ConventionsTestDbContext Create(string connectionString) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options);
}
