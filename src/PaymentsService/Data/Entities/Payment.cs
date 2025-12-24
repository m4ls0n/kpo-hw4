namespace PaymentsService.Data.Entities;

/// <summary>
/// класс Payment
/// </summary>
public sealed class Payment
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }

    public string UserId { get; set; } = string.Empty;
    public decimal Amount { get; set; }

    public PaymentStatus Status { get; set; }
    public string? Reason { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}