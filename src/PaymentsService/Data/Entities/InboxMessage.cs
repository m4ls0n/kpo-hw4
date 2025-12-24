namespace PaymentsService.Data.Entities;

/// <summary>
/// класс InboxMessage
/// </summary>
public sealed class InboxMessage
{
    public Guid MessageId { get; set; }
    public string Type { get; set; } = string.Empty;
    public DateTimeOffset ReceivedAt { get; set; }
    public string PayloadJson { get; set; } = string.Empty;
}