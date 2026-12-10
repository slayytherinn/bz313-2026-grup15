using System.Text.Json;
using Kroren.Api.Data.Entities;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Kroren.Api.Data.Conventions;

/// <summary>LocalizedText ↔ jsonb metni. Eksik ya da boş (null) dil alanları "" olarak okunur.</summary>
public sealed class LocalizedTextConverter() : ValueConverter<LocalizedText, string>(
    value => ToJson(value),
    json => FromJson(json))
{
    public static string ToJson(LocalizedText value) => JsonSerializer.Serialize(value);

    public static LocalizedText FromJson(string json)
    {
        var text = JsonSerializer.Deserialize<LocalizedText>(json) ?? new LocalizedText();
        return text with { Tr = text.Tr ?? "", En = text.En ?? "", Zh = text.Zh ?? "" };
    }
}

/// <summary>
/// Değişiklik takibi için karşılaştırıcı. LocalizedText değiştirilemez (record, init) olduğu için
/// içerik eşitliği yeterlidir; anlık kopya aynı nesne olabilir.
/// </summary>
public sealed class LocalizedTextComparer() : ValueComparer<LocalizedText>(
    (a, b) => a == b,
    value => value.GetHashCode(),
    value => value);
