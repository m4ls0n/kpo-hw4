namespace Shared.Contracts.Contracts;

/// <summary>
/// Record OrderPaymentRequested
/// </summary>
public sealed record OrderPaymentRequested(Guid OrderId, string UserId, decimal Amount);