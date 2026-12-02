namespace SouqSharm.SharedKernel.Errors;

/// <summary>
/// The only place in code where SharedKernel error keys are written.
/// Every key here must exist in <c>Errors/SharedKernel.errors.json</c> (and vice versa);
/// messages, error type and HTTP status live in that catalog, never in code.
/// </summary>
public static class SharedKernelErrorCodes
{
    /// <summary>Platform-wide errors (prefix GEN).</summary>
    public static class General
    {
        public const string Unexpected = "GEN.Unexpected";
        public const string Validation = "GEN.Validation";
        public const string NullValue = "GEN.NullValue";
        public const string Unauthorized = "GEN.Unauthorized";
        public const string Forbidden = "GEN.Forbidden";
        public const string NotFound = "GEN.NotFound";
        public const string TooManyRequests = "GEN.TooManyRequests";

        /// <summary>Another request changed the same data first (optimistic concurrency): reload and try again.</summary>
        public const string Conflict = "GEN.Conflict";

        /// <summary>The item already exists (a unique rule in the database) and the module did not map it to its own error.</summary>
        public const string Duplicate = "GEN.Duplicate";

        /// <summary>The item is locked by another request longer than the lock timeout: try again in a moment (503).</summary>
        public const string Busy = "GEN.Busy";
    }

    /// <summary>Generic input-validation rules (prefix VAL), used by the validation filter.</summary>
    public static class Validation
    {
        public const string Required = "VAL.Required";
        public const string MaxLength = "VAL.MaxLength";
        public const string MinLength = "VAL.MinLength";
        public const string Length = "VAL.Length";
        public const string Email = "VAL.Email";
        public const string Range = "VAL.Range";
        public const string GreaterThan = "VAL.GreaterThan";
        public const string GreaterThanOrEqual = "VAL.GreaterThanOrEqual";
        public const string LessThan = "VAL.LessThan";
        public const string LessThanOrEqual = "VAL.LessThanOrEqual";
        public const string Format = "VAL.Format";
        public const string Invalid = "VAL.Invalid";
    }

    public static class Sort
    {
        public const string UnknownField = "SK.Sort.UnknownField";
    }

    public static class Currency
    {
        public const string Empty = "SK.Currency.Empty";
        public const string NotSupported = "SK.Currency.NotSupported";
    }

    public static class Money
    {
        public const string Negative = "SK.Money.Negative";
        public const string TooManyDecimals = "SK.Money.TooManyDecimals";
        public const string CurrencyMismatch = "SK.Money.CurrencyMismatch";
    }

    public static class Approval
    {
        public const string NotPending = "SK.Approval.NotPending";
        public const string ReasonRequired = "SK.Approval.ReasonRequired";
    }

    public static class Media
    {
        public const string KeyInvalid = "SK.Media.KeyInvalid";
    }

    public static class LocalizedText
    {
        public const string Empty = "SK.LocalizedText.Empty";
        public const string UnsupportedLanguage = "SK.LocalizedText.UnsupportedLanguage";
        public const string InvalidCharacters = "SK.LocalizedText.InvalidCharacters";
    }
}
