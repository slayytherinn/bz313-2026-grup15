namespace Kroren.Api.Data.Conventions;

/// <summary>
/// Elle verilen kısıt ve indeks adları (Data/README.md). Tablo ve sütun adları snake_case yazılır.
/// Örnek: DbNames.Check("bills", "status_closed_at") → "ck_bills_status_closed_at".
/// </summary>
public static class DbNames
{
    /// <summary>CHECK kısıtı: ck_&lt;tablo&gt;_&lt;kural&gt;.</summary>
    public static string Check(string table, string rule) => $"ck_{table}_{rule}";

    /// <summary>Benzersiz indeks: ux_&lt;tablo&gt;_&lt;sütunlar ya da kural&gt;.</summary>
    public static string Unique(string table, params string[] parts) => $"ux_{table}_{string.Join('_', parts)}";

    /// <summary>Benzersiz olmayan indeks: ix_&lt;tablo&gt;_&lt;sütunlar&gt;.</summary>
    public static string Index(string table, params string[] parts) => $"ix_{table}_{string.Join('_', parts)}";
}
