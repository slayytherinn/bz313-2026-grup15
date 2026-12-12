using System.Text.Json.Serialization;

namespace Kroren.Api.Data.Entities;

/// <summary>
/// Çok dilli metin (docs/CONTRACT.md Bölüm 1): { "tr": "...", "en": "...", "zh": "..." }.
/// "tr" zorunludur, diğerleri boş olabilir. Veritabanında jsonb sütunda saklanır;
/// dönüşüm AppDbContext.ConfigureConventions içinde tek yerde tanımlıdır.
/// </summary>
public sealed record LocalizedText
{
    [JsonPropertyName("tr")]
    public string Tr { get; init; } = "";

    [JsonPropertyName("en")]
    public string En { get; init; } = "";

    [JsonPropertyName("zh")]
    public string Zh { get; init; } = "";
}
