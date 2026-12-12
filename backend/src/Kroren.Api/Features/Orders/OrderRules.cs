using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Features.Orders;

/// <summary>
/// Sipariş kuralları: alan sınırları ve izin verilen durum geçişleri
/// (docs/CONTRACT.md Bölüm 1.3, Bölüm 2.2 ve Bölüm 4, madde 10).
/// Veritabanını bilmez. Her metot işlem yapılabiliyorsa null, yapılamıyorsa sözleşmedeki hata kodunu döner.
/// </summary>
public static class OrderRules
{
    public const int MinQuantity = 1;
    public const int MaxQuantity = 20;
    public const int MaxLines = 30;
    public const int MaxCustomerNoteLength = 200;
    public const int MinReasonLength = 3;
    public const int MaxReasonLength = 200;

    // ---------- Sınırlar (Bölüm 1.3) ----------

    // Müşterinin gönderdiği yeni sipariş: en az 1, en fazla 30 satır; her satır 1–20 adet; not en fazla 200 karakter.
    public static string? CheckNewOrder(IReadOnlyCollection<int> quantities, string? customerNote)
    {
        if (quantities.Count == 0)
            return ErrorCodes.EmptyCart;

        if (quantities.Count > MaxLines)
            return ErrorCodes.ValidationFailed;

        if (quantities.Any(quantity => quantity < MinQuantity || quantity > MaxQuantity))
            return ErrorCodes.ValidationFailed;

        if (customerNote is not null && customerNote.Length > MaxCustomerNoteLength)
            return ErrorCodes.ValidationFailed;

        return null;
    }

    // Kasiyerin düzeltmesi: en az 1 satır; her satır 0–20 adet (0 = satır iptali, madde 10).
    public static string? CheckEditQuantities(IReadOnlyCollection<int> quantities)
    {
        if (quantities.Count == 0)
            return ErrorCodes.ValidationFailed;

        if (quantities.Any(quantity => quantity < 0 || quantity > MaxQuantity))
            return ErrorCodes.ValidationFailed;

        return null;
    }

    // Ret, düzeltme ve iptal gerekçesi zorunlu; baştaki ve sondaki boşluklar sayılmaz, 3–200 karakter.
    public static string? CheckReason(string? reason)
    {
        var length = reason?.Trim().Length ?? 0;

        if (length < MinReasonLength || length > MaxReasonLength)
            return ErrorCodes.ValidationFailed;

        return null;
    }

    // ---------- Durum geçişleri (Bölüm 2.2) ----------

    // PendingApproval → Approved
    public static string? CanApprove(OrderStatus status) =>
        status == OrderStatus.PendingApproval ? null : ErrorCodes.OrderNotPending;

    // PendingApproval → Rejected
    public static string? CanReject(OrderStatus status) =>
        status == OrderStatus.PendingApproval ? null : ErrorCodes.OrderNotPending;

    // Düzeltme yalnızca PendingApproval ve Approved siparişlerde yapılır (madde 10).
    public static string? CanEdit(OrderStatus status) =>
        status is OrderStatus.PendingApproval or OrderStatus.Approved ? null : ErrorCodes.OrderNotEditable;

    // Approved → Cancelled
    public static string? CanCancel(OrderStatus status) =>
        status == OrderStatus.Approved ? null : ErrorCodes.OrderNotEditable;
}