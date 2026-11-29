using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Providers;

namespace SouqSharm.SharedServices.Contracts.Payments;

/// <summary>
/// Hosted-checkout payment provider. Card data never reaches our servers:
/// we create a session, redirect the customer, then confirm the status (webhook or polling).
/// </summary>
public interface IPaymentGateway : IProvider
{
    Task<Result<PaymentSession>> CreatePaymentAsync(PaymentRequest request, CancellationToken cancellationToken = default);

    Task<Result<PaymentStatus>> GetStatusAsync(string providerPaymentId, CancellationToken cancellationToken = default);

    Task<Result<RefundResult>> RefundAsync(RefundRequest request, CancellationToken cancellationToken = default);
}

/// <param name="Reference">Our order/booking reference — also the idempotency key at the provider.</param>
public sealed record PaymentRequest(string Reference, Money Amount, Uri ReturnUrl, string CustomerEmail, string? CustomerPhone = null);

public sealed record PaymentSession(string ProviderPaymentId, Uri RedirectUrl, DateTimeOffset ExpiresAtUtc);

public sealed record RefundRequest(string ProviderPaymentId, Money Amount, string Reason);

public sealed record RefundResult(string ProviderRefundId, PaymentStatus Status);

public enum PaymentStatus
{
    Pending = 0,
    Succeeded = 1,
    Failed = 2,
    Cancelled = 3,
    Refunded = 4,
    PartiallyRefunded = 5,
}
