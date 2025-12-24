namespace PaymentsService.Data.Entities;

/// <summary>
/// класс Account
/// </summary>
public sealed class Account
{
    public string UserId { get; set; } = string.Empty;
    public decimal Balance { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}