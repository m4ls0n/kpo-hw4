using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OrdersService.Data;
using OrdersService.Data.Entities;
using OrdersService.Messaging;
using OrdersService.Messaging.RabbitMq;
using OrdersService.Realtime;
using Shared.Contracts.Contracts;
using Shared.Contracts.Messaging;
using Microsoft.Extensions.DependencyInjection;

namespace OrdersService.Background;

/// <summary>
/// класс PaymentEventsConsumer
/// </summary>
public sealed class PaymentEventsConsumer : BackgroundService
{
    private const string QueueBaseName = "orders.payment.events";
    private readonly IServiceProvider _sp;
    private readonly IOrderStatusNotifier _notifier;
    private readonly ILogger<PaymentEventsConsumer> _logger;
    private RabbitMqConsumer? _consumer;
    private string? _queueName;

    /// <summary>
    /// создает консьюмер событий оплаты
    /// </summary>
    public PaymentEventsConsumer(IServiceProvider sp, IOrderStatusNotifier notifier, ILogger<PaymentEventsConsumer> logger)
    {
        _sp = sp;
        _notifier = notifier;
        _logger = logger;
    }

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        // инициализируем consumer один раз при старте сервиса
        var conn = _sp.GetRequiredService<IRabbitMqConnection>();
        var consLogger = _sp.GetRequiredService<ILogger<RabbitMqConsumer>>();
        _consumer = new RabbitMqConsumer(conn, consLogger);

        var instanceId = Environment.GetEnvironmentVariable("GOZO_INSTANCE_ID") ?? Environment.GetEnvironmentVariable("HOSTNAME") ?? Environment.MachineName;
        _queueName = $"{QueueBaseName}.{instanceId}";

        _consumer.DeclareAndBind(_queueName, new[] { RoutingKeys.PaymentSucceeded, RoutingKeys.PaymentFailed });
        _consumer.Start(_queueName, HandleAsync, cancellationToken);

        return base.StartAsync(cancellationToken);
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.Delay(Timeout.Infinite, stoppingToken);

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        _consumer?.Dispose();
        return base.StopAsync(cancellationToken);
    }

    private async Task HandleAsync(MessageEnvelope env, CancellationToken ct)
    {
        using var scope = _sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();

        var now = DateTimeOffset.UtcNow;

        var already = await db.InboxMessages.AsNoTracking().AnyAsync(x => x.MessageId == env.MessageId, ct);
        if (already)
        {
            _logger.LogInformation("Duplicate payment event {MessageId} ignored", env.MessageId);
            return;
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        int updated;
        string userId;
        Guid orderId;
        string statusText;

        if (env.Type == nameof(PaymentSucceeded))
        {
            var payload = env.Payload.Deserialize<PaymentSucceeded>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidOperationException("Bad payload for PaymentSucceeded");

            userId = payload.UserId;
            orderId = payload.OrderId;
            statusText = "FINISHED";

            updated = await db.Database.ExecuteSqlInterpolatedAsync($@"
UPDATE orders
SET status={(int)OrderStatus.Finished}, updated_at={now}
WHERE ""Id""={payload.OrderId} AND status={(int)OrderStatus.New};", ct);
        }
        else if (env.Type == nameof(PaymentFailed))
        {
            var payload = env.Payload.Deserialize<PaymentFailed>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidOperationException("Bad payload for PaymentFailed");

            userId = payload.UserId;
            orderId = payload.OrderId;
            statusText = "CANCELLED";

            updated = await db.Database.ExecuteSqlInterpolatedAsync($@"
UPDATE orders
SET status={(int)OrderStatus.Cancelled}, updated_at={now}
WHERE ""Id""={payload.OrderId} AND status={(int)OrderStatus.New};", ct);
        }
        else
        {
            _logger.LogWarning("Unknown message type: {Type}", env.Type);
            return;
        }

        db.InboxMessages.Add(new InboxMessage {MessageId = env.MessageId, Type = env.Type, ReceivedAt = now});

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        {
            await tx.RollbackAsync(ct);
            _logger.LogInformation("Duplicate payment event {MessageId} ignored", env.MessageId);
            return;
        }

        _logger.LogInformation("Order {OrderId} set {Status} (rows={Rows})", orderId, statusText, updated);

        if (updated > 0)
        {
            await _notifier.NotifyStatusChangedAsync(userId, orderId, statusText, ct);
        }
    }
}