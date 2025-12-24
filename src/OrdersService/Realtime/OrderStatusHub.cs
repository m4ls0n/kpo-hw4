using Microsoft.AspNetCore.SignalR;

namespace OrdersService.Realtime;

/// <summary>
/// SignalR-хаб для доставки обновлений статуса заказов в реальном времени
/// использует WebSocket (при наличии) и автоматически падает на long-polling при необходимости
/// </summary>
public sealed class OrderStatusHub : Hub
{
    /// <summary>
    /// при подключении добавляет клиента в группу пользователя, если указан query-параметр <c>user_id</c>
    /// </summary>
    public override async Task OnConnectedAsync()
    {
        var httpCtx = Context.GetHttpContext();
        var userId = httpCtx?.Request.Query["user_id"].ToString();

        if (!string.IsNullOrWhiteSpace(userId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, userId);
        }

        await base.OnConnectedAsync();
    }
}