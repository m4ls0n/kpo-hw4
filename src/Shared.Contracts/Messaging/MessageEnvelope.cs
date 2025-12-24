using System.Text.Json;

namespace Shared.Contracts.Messaging;

/// <summary>
/// унифицированная обертка для сообщений в брокере
/// </summary>
public sealed record MessageEnvelope(Guid MessageId, string Type, DateTimeOffset OccurredAt, JsonElement Payload);