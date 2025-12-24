using Microsoft.AspNetCore.SignalR;

namespace OrdersService.Realtime;

/// <summary>
/// реализация уведомлений о смене статуса заказа через SignalR
/// </summary>
public sealed class OrderStatusNotifier : IOrderStatusNotifier
{
    private readonly IHubContext<OrderStatusHub> _hub;

    /// <summary>
    /// конструктор
    /// </summary>
    public OrderStatusNotifier(IHubContext<OrderStatusHub> hub) => _hub = hub;

    public Task NotifyStatusChangedAsync(string userId, Guid orderId, string newStatus, CancellationToken ct = default) => _hub.Clients.Group(userId).SendAsync("orderStatusChanged", new {orderId = orderId.ToString(), status = newStatus}, ct);
}