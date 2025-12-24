namespace Shared.Contracts.Contracts;

/// <summary>
/// Record PaymentSucceeded
/// </summary>
public sealed record PaymentSucceeded(Guid OrderId, string UserId, decimal Amount);