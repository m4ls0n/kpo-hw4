namespace OrdersService.Realtime;

/// <summary>
/// абстракция для отправки уведомлений о смене статуса заказа
/// </summary>
public interface IOrderStatusNotifier
{
    /// <summary>
    /// уведомляет клиентов пользователя о смене статуса заказа
    /// </summary>
    Task NotifyStatusChangedAsync(string userId, Guid orderId, string newStatus, CancellationToken ct = default);
}