using System.Text;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Shared.Contracts.Messaging;

namespace OrdersService.Messaging.RabbitMq;

/// <summary>
/// паблишер сообщений в RabbitMQ
/// публикация считается успешной только если: брокер подтвердил запись сообщения (publisher confirms); сообщение не было возвращено отправителю как unroutable (mandatory publish + BasicReturn)
/// это важно для гарантированной доставки в рамках Outbox-паттерна: если сообщение не может быть маршрутизировано (нет привязок), мы НЕ помечаем его как published, и повторяем отправку позже
/// </summary>
public sealed class RabbitMqPublisher : IMessagePublisher
{
    private readonly IRabbitMqConnection _conn;
    private readonly ILogger<RabbitMqPublisher> _logger;

    /// <summary>
    /// конструктор
    /// </summary>
    public RabbitMqPublisher(IRabbitMqConnection conn, ILogger<RabbitMqPublisher> logger)
    {
        _conn = conn;
        _logger = logger;
    }

    /// <summary>
    /// публикует сообщение в topic-exchange с заданным routing key
    /// </summary>
    public Task PublishAsync(string routingKey, MessageEnvelope envelope, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var json = MessageEnvelopeFactory.Serialize(envelope);
        var body = Encoding.UTF8.GetBytes(json);

        using var ch = _conn.CreateChannel();

        ch.ExchangeDeclare(
            exchange: _conn.Options.Exchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false);

        ch.ConfirmSelect();

        var props = ch.CreateBasicProperties();
        props.Persistent = true;
        props.DeliveryMode = 2;
        props.ContentType = "application/json";
        props.MessageId = envelope.MessageId.ToString();
        props.CorrelationId = envelope.MessageId.ToString();
        props.Type = envelope.Type;
        props.Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds());

        var corrId = props.CorrelationId;
        var returned = false;
        var returnInfo = string.Empty;

        EventHandler<BasicReturnEventArgs>? onReturn = (_, ea) =>
        {
            if (!string.IsNullOrWhiteSpace(corrId) && ea.BasicProperties?.CorrelationId == corrId)
            {
                returned = true;
                returnInfo = $"replyCode={ea.ReplyCode}, replyText={ea.ReplyText}, exchange={ea.Exchange}, routingKey={ea.RoutingKey}";
            }
        };

        ch.BasicReturn += onReturn;

        try
        {
            ch.BasicPublish(exchange: _conn.Options.Exchange, routingKey: routingKey, mandatory: true, basicProperties: props, body: body);

            ch.WaitForConfirmsOrDie(TimeSpan.FromSeconds(5));

            if (returned)
            {
                throw new InvalidOperationException($"RabbitMQ returned unroutable message: {returnInfo}");
            }

            _logger.LogDebug("Published {Type} id={MessageId} routingKey={RoutingKey}", envelope.Type, envelope.MessageId, routingKey);

            return Task.CompletedTask;
        }
        finally
        {
            ch.BasicReturn -= onReturn;
        }
    }
}