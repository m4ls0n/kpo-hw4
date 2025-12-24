using System.Text.Json;

namespace Shared.Contracts.Messaging;

/// <summary>
/// фабрика/утилиты для создания и сериализации MessageEnvelope
/// </summary>
public static class MessageEnvelopeFactory
{
    private static readonly JsonSerializerOptions SerializeOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static readonly JsonSerializerOptions DeserializeOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };
    public static MessageEnvelope Create(Guid messageId, string type, DateTimeOffset occurredAt, string payloadJson)
    {
        using var doc = JsonDocument.Parse(payloadJson);
        return new MessageEnvelope(messageId, type, occurredAt, doc.RootElement.Clone());
    }

    public static string Serialize(MessageEnvelope env) => JsonSerializer.Serialize(env, SerializeOptions);

    public static MessageEnvelope Deserialize(ReadOnlySpan<byte> bytes) => JsonSerializer.Deserialize<MessageEnvelope>(bytes, DeserializeOptions) ?? throw new InvalidOperationException("Failed to deserialize MessageEnvelope.");
}