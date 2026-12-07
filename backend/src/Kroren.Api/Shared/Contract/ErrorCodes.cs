// docs/CONTRACT.md Bölüm 1.2'nin kod karşılığı. Sözleşme dosyasıdır.

namespace Kroren.Api.Shared.Contract;

public static class ErrorCodes
{
    public const string ValidationFailed = "VALIDATION_FAILED";
    public const string EmptyCart = "EMPTY_CART";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string InvalidTablePin = "INVALID_TABLE_PIN";
    public const string TableSessionRequired = "TABLE_SESSION_REQUIRED";
    public const string ForbiddenRole = "FORBIDDEN_ROLE";
    public const string TableNotFound = "TABLE_NOT_FOUND";
    public const string NotFound = "NOT_FOUND";
    public const string ProductUnavailable = "PRODUCT_UNAVAILABLE";
    public const string IngredientNotRemovable = "INGREDIENT_NOT_REMOVABLE";
    public const string OrderNotPending = "ORDER_NOT_PENDING";
    public const string OrderNotEditable = "ORDER_NOT_EDITABLE";
    public const string AmountExceedsRemaining = "AMOUNT_EXCEEDS_REMAINING";
    public const string BillClosed = "BILL_CLOSED";
    public const string DuplicateValue = "DUPLICATE_VALUE";
    public const string TableHasOpenBill = "TABLE_HAS_OPEN_BILL";
    public const string BillHasPayments = "BILL_HAS_PAYMENTS";
    public const string OrderItemNotTransferable = "ORDER_ITEM_NOT_TRANSFERABLE";
    public const string TableInactive = "TABLE_INACTIVE";
    public const string PrintJobNotFailed = "PRINT_JOB_NOT_FAILED";
    public const string PrintJobNotPending = "PRINT_JOB_NOT_PENDING";
    public const string TooManyAttempts = "TOO_MANY_ATTEMPTS";
}
