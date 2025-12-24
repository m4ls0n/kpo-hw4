using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace PaymentsService.Messaging.RabbitMq;

/// <summary>
/// реализация подключения к RabbitMQ
/// держит единое подключение на сервис и создает каналы по требованию
/// </summary>
public sealed class RabbitMqConnection : IRabbitMqConnection
{
    private readonly IConnection _connection;
    public RabbitMqOptions Options { get; }
    public IConnection Connection => _connection;

    /// <summary>
    /// создает подключение к RabbitMQ и гарантирует наличие exchange
    /// </summary>
    public RabbitMqConnection(RabbitMqOptions options, ILogger<RabbitMqConnection> logger)
    {
        Options = options;

        var factory = new ConnectionFactory
        {
            HostName = options.Host,
            Port = options.Port,
            UserName = options.User,
            Password = options.Password,
            DispatchConsumersAsync = true,
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
        };

        _connection = factory.CreateConnection();

        logger.LogInformation("RabbitMQ connected: {Host}:{Port}; exchange={Exchange}", options.Host, options.Port, options.Exchange);

        using var ch = _connection.CreateModel();
        ch.ExchangeDeclare(exchange: options.Exchange, type: ExchangeType.Topic, durable: true, autoDelete: false);
    }

    public IModel CreateChannel() => _connection.CreateModel();

    public void Dispose()
    {
        try
        {
            _connection.Close();
        }
        catch
        {
            
        }

        _connection.Dispose();
    }
}