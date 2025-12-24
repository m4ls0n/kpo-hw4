using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OrdersService.Data;
using OrdersService.Data.Entities;
using OrdersService.Messaging;
using OrdersService.Middleware;
using Shared.Contracts.Contracts;

namespace OrdersService.Api;

/// <summary>
/// класс OrdersEndpoints
/// </summary>
public static class OrdersEndpoints
{
    public static IEndpointRouteBuilder MapOrdersEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/orders").WithTags("Orders");

        g.MapPost("/", CreateOrder).WithName("CreateOrder").WithSummary("Создать заказ (асинхронно запускает оплату)").Produces<CreateOrderResponse>(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status400BadRequest);

        g.MapGet("/", ListOrders).WithName("ListOrders").WithSummary("Получить список заказов пользователя");

        g.MapGet("/{orderId:guid}", GetOrder).WithName("GetOrder").WithSummary("Получить заказ и статус");

        return app;
    }

    private static async Task<IResult> CreateOrder(HttpContext ctx, OrdersDbContext db, CreateOrderRequest req, CancellationToken ct)
    {
        var userId = UserIdMiddleware.GetUserId(ctx);

        if (req.Amount <= 0) 
        {
            return Results.Problem("Amount must be > 0", statusCode: 400);
        }

        var orderId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        using var tx = await db.Database.BeginTransactionAsync(ct);

        var order = new Order{Id = orderId, UserId = userId, Amount = req.Amount, Description = req.Description ?? string.Empty, Status = OrderStatus.New, CreatedAt = now, UpdatedAt = now};
        db.Orders.Add(order);

        var payload = JsonSerializer.Serialize(new OrderPaymentRequested(orderId, userId, req.Amount), new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });

        db.OutboxMessages.Add(new OutboxMessage {Id = Guid.NewGuid(), OccurredAt = now, Type = nameof(OrderPaymentRequested), RoutingKey = RoutingKeys.OrderPaymentRequested, PayloadJson = payload, Attempts = 0});

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return Results.Created($"/orders/{orderId}", new CreateOrderResponse(orderId, order.Status.ToString().ToUpperInvariant()));
    }

    private static async Task<IResult> ListOrders(HttpContext ctx, OrdersDbContext db, CancellationToken ct)
    {
        var userId = UserIdMiddleware.GetUserId(ctx);

        var list = await db.Orders.Where(x => x.UserId == userId).OrderByDescending(x => x.CreatedAt).Select(x => new {x.Id, x.Amount, x.Description, Status = x.Status.ToString().ToUpperInvariant(), x.CreatedAt, x.UpdatedAt}).ToListAsync(ct);

        return Results.Ok(list);
    }

    private static async Task<IResult> GetOrder(HttpContext ctx, OrdersDbContext db, Guid orderId, CancellationToken ct)
    {
        var userId = UserIdMiddleware.GetUserId(ctx);

        var order = await db.Orders.Where(x => x.Id == orderId && x.UserId == userId).Select(x => new {x.Id, x.Amount, x.Description, Status = x.Status.ToString().ToUpperInvariant(), x.CreatedAt, x.UpdatedAt}).SingleOrDefaultAsync(ct);

        return order is null ? Results.NotFound() : Results.Ok(order);
    }
}