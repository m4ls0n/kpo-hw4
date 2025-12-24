using System.Text;
using System.Threading;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Shared.Contracts.Messaging;

namespace PaymentsService.Messaging.RabbitMq;

/// <summary>
/// паблишер сообщений в RabbitMQ
/// публикация считается успешной только если: брокер подтвердил запись сообщения (publisher confirms); сообщение не было возвращено как "unroutable" (mandatory + BasicReturn)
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

    public Task PublishAsync(string routingKey, MessageEnvelope envelope, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var json = MessageEnvelopeFactory.Serialize(envelope);
        var body = Encoding.UTF8.GetBytes(json);

        using var ch = _conn.CreateChannel();

        ch.ExchangeDeclare(exchange: _conn.Options.Exchange, type: ExchangeType.Topic, durable: true, autoDelete: false);

        ch.ConfirmSelect();

        var props = ch.CreateBasicProperties();
        props.Persistent = true;
        props.DeliveryMode = 2;
        props.ContentType = "application/json";

        var correlationId = envelope.MessageId.ToString();
        props.MessageId = correlationId;
        props.CorrelationId = correlationId;
        props.Type = envelope.Type;
        props.Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds());

        var returnedFlag = 0;
        var sync = new object();
        string? returnInfo = null;

        EventHandler<BasicReturnEventArgs> onReturn = (_, ea) =>
        {
            if (ea.BasicProperties?.CorrelationId == correlationId)
            {
                Interlocked.Exchange(ref returnedFlag, 1);
                lock (sync)
                {
                    returnInfo = $"replyCode={ea.ReplyCode}; replyText={ea.ReplyText}; exchange={ea.Exchange}; rk={ea.RoutingKey}";
                }
            }
        };

        ch.BasicReturn += onReturn;

        try
        {
            ch.BasicPublish(exchange: _conn.Options.Exchange, routingKey: routingKey, mandatory: true, basicProperties: props, body: body);

            ch.WaitForConfirmsOrDie(TimeSpan.FromSeconds(5));

            if (Volatile.Read(ref returnedFlag) == 1)
            {
                string? info;
                lock (sync)
                {
                    info = returnInfo;
                }

                throw new InvalidOperationException($"RabbitMQ returned unroutable message. {info}");
            }
        }
        finally
        {
            ch.BasicReturn -= onReturn;
        }

        _logger.LogDebug("Published message {MessageId} type={Type} rk={RK}", envelope.MessageId, envelope.Type, routingKey);

        return Task.CompletedTask;
    }
}