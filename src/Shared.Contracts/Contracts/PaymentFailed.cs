namespace Shared.Contracts.Contracts;

/// <summary>
/// Record PaymentFailed
/// </summary>
public sealed record PaymentFailed(Guid OrderId, string UserId, decimal Amount, string Reason);