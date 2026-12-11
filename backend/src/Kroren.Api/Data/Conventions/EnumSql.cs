namespace Kroren.Api.Data.Conventions;

/// <summary>
/// Enum değerlerinin SQL listesi; CHECK (sütun IN (...)) kısıtları için.
/// Örnek: EnumSql.ValuesOf&lt;WaiterCallStatus&gt;() → "'Open', 'Closed'".
/// Değerler Shared/Contract/Enums.cs'ten gelir; elle yazılmaz.
/// </summary>
public static class EnumSql
{
    public static string ValuesOf<TEnum>() where TEnum : struct, Enum =>
        string.Join(", ", Enum.GetNames<TEnum>().Select(name => $"'{name}'"));
}
