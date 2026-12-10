namespace Kroren.Api.Features.Auth;

/// <summary>
/// Rol politikalarının adları. Uç noktalarda şöyle kullanılır:
/// .RequireAuthorization(AuthPolicies.CashierOrManager)
/// </summary>
public static class AuthPolicies
{
    /// <summary>Yalnızca Manager.</summary>
    public const string ManagerOnly = "ManagerOnly";

    /// <summary>Manager ve Cashier.</summary>
    public const string CashierOrManager = "CashierOrManager";

    /// <summary>Manager, Cashier ve Waiter.</summary>
    public const string AnyStaff = "AnyStaff";

    /// <summary>Yalnızca fiş programı (Printer).</summary>
    public const string PrinterOnly = "PrinterOnly";

    /// <summary>QR ile oturum açmış müşteri.</summary>
    public const string TableSession = "TableSession";
}