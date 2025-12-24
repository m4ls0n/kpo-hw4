using RabbitMQ.Client;

namespace OrdersService.Messaging.RabbitMq;

/// <summary>
/// контракт подключения к RabbitMQ
/// </summary>
public interface IRabbitMqConnection : IDisposable
{
    IConnection Connection { get; }
    IModel CreateChannel();
    RabbitMqOptions Options { get; }
}