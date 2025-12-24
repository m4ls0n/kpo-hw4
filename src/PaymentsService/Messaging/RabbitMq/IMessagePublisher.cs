using RabbitMQ.Client;
using Shared.Contracts.Messaging;

namespace PaymentsService.Messaging.RabbitMq;

/// <summary>
/// контракт подключения к RabbitMQ
/// </summary>
public interface IMessagePublisher
{
    Task PublishAsync(string routingKey, MessageEnvelope envelope, CancellationToken ct = default);
}