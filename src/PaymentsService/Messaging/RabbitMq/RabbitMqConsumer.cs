using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Shared.Contracts.Messaging;

namespace PaymentsService.Messaging.RabbitMq;

/// <summary>
/// класс RabbitMqConsumer
/// </summary>
public sealed class RabbitMqConsumer : IDisposable
{
    private readonly IRabbitMqConnection _conn;
    private readonly ILogger<RabbitMqConsumer> _logger;
    private readonly IModel _ch;
    private string? _consumerTag;

    public RabbitMqConsumer(IRabbitMqConnection conn, ILogger<RabbitMqConsumer> logger)
    {
        _conn = conn;
        _logger = logger;
        _ch = conn.CreateChannel();
        _ch.BasicQos(0, 10, false);
    }

    public void DeclareAndBind(string queueName, IEnumerable<string> routingKeys)
    {
        _ch.QueueDeclare(queue: queueName, durable: true, exclusive: false, autoDelete: false);
        foreach (var key in routingKeys)
        {
            _ch.QueueBind(queue: queueName, exchange: _conn.Options.Exchange, routingKey: key);
        }
    }

    public void Start(string queueName, Func<MessageEnvelope, CancellationToken, Task> handler, CancellationToken stoppingToken)
    {
        var consumer = new AsyncEventingBasicConsumer(_ch);
        consumer.Received += async (_, ea) =>
        {
            try
            {
                var env = MessageEnvelopeFactory.Deserialize(ea.Body.Span);
                await handler(env, stoppingToken);
                _ch.BasicAck(ea.DeliveryTag, multiple: false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Message handling failed, nack+requeue");
                _ch.BasicNack(ea.DeliveryTag, multiple: false, requeue: true);
            }
        };

        _consumerTag = _ch.BasicConsume(queue: queueName, autoAck: false, consumer: consumer);
        _logger.LogInformation("Consuming queue {Queue}", queueName);
    }

    public void Dispose()
    {
        try
        {
            if (_consumerTag is not null)
            {
                _ch.BasicCancel(_consumerTag);
            }
        }
        catch { }
        _ch.Dispose();
    }
}