using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PaymentsService.Data;
using PaymentsService.Data.Entities;
using PaymentsService.Messaging;
using PaymentsService.Messaging.RabbitMq;
using Shared.Contracts.Contracts;
using Shared.Contracts.Messaging;
using Microsoft.Extensions.DependencyInjection;

namespace PaymentsService.Background;

/// <summary>
/// класс PaymentRequestsConsumer
/// </summary>
public sealed class PaymentRequestsConsumer : BackgroundService
{
    private const string QueueName = "payments.order.requests";

    private readonly IServiceProvider _sp;
    private readonly ILogger<PaymentRequestsConsumer> _logger;
    private RabbitMqConsumer? _consumer;

    public PaymentRequestsConsumer(IServiceProvider sp, ILogger<PaymentRequestsConsumer> logger)
    {
        _sp = sp;
        _logger = logger;
    }

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        var conn = _sp.GetRequiredService<IRabbitMqConnection>();
        var consLogger = _sp.GetRequiredService<ILogger<RabbitMqConsumer>>();
        _consumer = new RabbitMqConsumer(conn, consLogger);
        _consumer.DeclareAndBind(QueueName, new[] { RoutingKeys.OrderPaymentRequested });
        _consumer.Start(QueueName, HandleAsync, cancellationToken);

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
        if (env.Type != nameof(OrderPaymentRequested))
        {
            _logger.LogWarning("Unexpected message type: {Type}", env.Type);
            return;
        }

        var req = env.Payload.Deserialize<OrderPaymentRequested>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidOperationException("Bad payload for OrderPaymentRequested");

        if (req.Amount <= 0)
        {
            _logger.LogWarning("Skip invalid amount: {Amount}", req.Amount);
            return;
        }

        using var scope = _sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();

        using var tx = await db.Database.BeginTransactionAsync(ct);

        try
        {
            db.InboxMessages.Add(new InboxMessage
            {
                MessageId = env.MessageId,
                Type = env.Type,
                ReceivedAt = DateTimeOffset.UtcNow,
                PayloadJson = env.Payload.GetRawText()
            });
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            _logger.LogInformation("Duplicate inbox message {MessageId} ignored", env.MessageId);
            await tx.RollbackAsync(ct);
            return;
        }

        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            OrderId = req.OrderId,
            UserId = req.UserId,
            Amount = req.Amount,
            Status = PaymentStatus.Processing,
            CreatedAt = DateTimeOffset.UtcNow
        };

        try
        {
            db.Payments.Add(payment);
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            _logger.LogInformation("Payment already exists for order {OrderId} (exactly-once)", req.OrderId);
            await tx.CommitAsync(ct);
            return;
        }

        var account = await db.Accounts.SingleOrDefaultAsync(a => a.UserId == req.UserId, ct);
        if (account is null)
        {
            payment.Status = PaymentStatus.Failed;
            payment.Reason = "ACCOUNT_NOT_FOUND";

            await AddOutboxAsync(db, nameof(PaymentFailed), RoutingKeys.PaymentFailed, new PaymentFailed(req.OrderId, req.UserId, req.Amount, payment.Reason), ct);

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return;
        }

        var affected = await db.Database.ExecuteSqlInterpolatedAsync($@"
UPDATE accounts
SET balance = balance - {req.Amount}
WHERE user_id = {req.UserId} AND balance >= {req.Amount};", ct);

        if (affected == 1)
        {
            payment.Status = PaymentStatus.Succeeded;

            await AddOutboxAsync(db, nameof(PaymentSucceeded), RoutingKeys.PaymentSucceeded, new PaymentSucceeded(req.OrderId, req.UserId, req.Amount), ct);
        }
        else
        {
            payment.Status = PaymentStatus.Failed;
            payment.Reason = "INSUFFICIENT_FUNDS";

            await AddOutboxAsync(db, nameof(PaymentFailed), RoutingKeys.PaymentFailed, new PaymentFailed(req.OrderId, req.UserId, req.Amount, payment.Reason), ct);
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private static Task AddOutboxAsync(PaymentsDbContext db, string type, string routingKey, object payload, CancellationToken ct)
    {
        var payloadJson = JsonSerializer.Serialize(payload, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });

        db.OutboxMessages.Add(new OutboxMessage
        {
            Id = Guid.NewGuid(),
            OccurredAt = DateTimeOffset.UtcNow,
            Type = type,
            RoutingKey = routingKey,
            PayloadJson = payloadJson,
            Attempts = 0
        });

        return Task.CompletedTask;
    }
}