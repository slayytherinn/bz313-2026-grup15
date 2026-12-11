namespace Kroren.Api.Data.Conventions;

/// <summary>
/// Çok dilli metin (jsonb) sütunları için CHECK ifadeleri (docs/CONTRACT.md Bölüm 1, "Çok dilli metin").
/// Örnek: LocalizedTextSql.TurkishRequired("name") → "coalesce(name->>'tr', '') <> ''".
/// </summary>
public static class LocalizedTextSql
{
    /// <summary>
    /// Türkçe metin boş olamaz. tr anahtarı hiç yoksa ->> NULL döner ve PostgreSQL NULL sonucu
    /// CHECK'ten geçirir; coalesce NULL'u boş metne çevirdiği için o durumda da kayıt reddedilir.
    /// </summary>
    public static string TurkishRequired(string column) => $"coalesce({column}->>'tr', '') <> ''";
}
