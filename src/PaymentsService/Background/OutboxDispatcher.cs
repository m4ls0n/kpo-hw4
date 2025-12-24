using Microsoft.EntityFrameworkCore;
using PaymentsService.Data;
using PaymentsService.Messaging.RabbitMq;
using Shared.Contracts.Messaging;
using Microsoft.Extensions.DependencyInjection;

namespace PaymentsService.Background;

/// <summary>
/// класс OutboxDispatcher
/// </summary>
public sealed class OutboxDispatcher : BackgroundService
{
    private readonly IServiceProvider _sp;
    private readonly ILogger<OutboxDispatcher> _logger;

    public OutboxDispatcher(IServiceProvider sp, ILogger<OutboxDispatcher> logger)
    {
        _sp = sp;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Outbox dispatcher started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _sp.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();
                var publisher = scope.ServiceProvider.GetRequiredService<IMessagePublisher>();

                var batch = await db.OutboxMessages.Where(x => x.PublishedAt == null).OrderBy(x => x.OccurredAt).Take(20).ToListAsync(stoppingToken);

                if (batch.Count == 0)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(500), stoppingToken);
                    continue;
                }

                foreach (var msg in batch)
                {
                    try
                    {
                        var env = MessageEnvelopeFactory.Create(msg.Id, msg.Type, msg.OccurredAt, msg.PayloadJson);
                        await publisher.PublishAsync(msg.RoutingKey, env, stoppingToken);

                        msg.PublishedAt = DateTimeOffset.UtcNow;
                        msg.Attempts += 1;
                        msg.LastError = null;

                        await db.SaveChangesAsync(stoppingToken);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to publish outbox message {Id}", msg.Id);
                        msg.Attempts += 1;
                        msg.LastError = ex.Message;
                        await db.SaveChangesAsync(stoppingToken);
                        await Task.Delay(TimeSpan.FromMilliseconds(250), stoppingToken);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Outbox dispatcher loop error");
                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
            }
        }
    }
}