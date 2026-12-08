using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ww.Blaze.Protocol;

/// <summary>Source-generated JSON for the wire (camelCase, no nulls written, a <c>type</c> discriminator on every message).</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ClientMessage))]
[JsonSerializable(typeof(ServerMessage))]
[JsonSerializable(typeof(CatalogDto))]
public sealed partial class ProtocolJsonContext : JsonSerializerContext;

/// <summary>How the server reads what a client sent: a missing field or a null where none is allowed is an error. Server messages cannot be read this way, because nulls are not written.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(ClientMessage))]
internal sealed partial class ClientReadContext : JsonSerializerContext;

public static class ProtocolJson
{
    public static string Write(ClientMessage m) => JsonSerializer.Serialize(m, ProtocolJsonContext.Default.ClientMessage);
    public static string Write(ServerMessage m) => JsonSerializer.Serialize(m, ProtocolJsonContext.Default.ServerMessage);
    public static string Write(CatalogDto c) => JsonSerializer.Serialize(c, ProtocolJsonContext.Default.CatalogDto);

    /// <summary>Every unreadable client message is a <see cref="JsonException"/>, also the one without a <c>type</c>.</summary>
    public static ClientMessage ReadClient(string json)
    {
        try { return JsonSerializer.Deserialize(json, ClientReadContext.Default.ClientMessage) ?? throw new JsonException("Empty message."); }
        catch (NotSupportedException e) { throw new JsonException("The message has no type.", e); }
    }

    /// <summary>The type and number of a server message this build does not know (a newer server); null when it is a known type or no message at all.</summary>
    public static (string Type, long Seq, long ReplyTo)? UnknownServerMessage(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("type", out var t) || t.ValueKind != JsonValueKind.String) return null;
        string type = t.GetString()!;
        if (ProtocolJsonContext.Default.ServerMessage.PolymorphismOptions!.DerivedTypes.Any(d => type.Equals(d.TypeDiscriminator))) return null;
        long Number(string name) => doc.RootElement.TryGetProperty(name, out var n) && n.ValueKind == JsonValueKind.Number && n.TryGetInt64(out var v) ? v : 0;
        return (type, Number("seq"), Number("replyTo"));
    }
    public static ServerMessage ReadServer(string json) => JsonSerializer.Deserialize(json, ProtocolJsonContext.Default.ServerMessage) ?? throw new JsonException("Empty message.");
    public static CatalogDto ReadCatalog(string json) => JsonSerializer.Deserialize(json, ProtocolJsonContext.Default.CatalogDto) ?? throw new JsonException("Empty catalog.");
}
