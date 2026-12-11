namespace Kroren.Api.Data.Conventions;

/// <summary>
/// Çok dilli metin (jsonb) sütunları için CHECK ifadeleri (docs/CONTRACT.md Bölüm 1, "Çok dilli metin").
/// Örnek: LocalizedTextSql.TurkishRequired("name") → "name->>'tr' <> ''".
/// </summary>
public static class LocalizedTextSql
{
    /// <summary>Türkçe metin boş olamaz.</summary>
    public static string TurkishRequired(string column) => $"{column}->>'tr' <> ''";
}