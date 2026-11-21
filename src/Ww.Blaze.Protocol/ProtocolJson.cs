using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ww.Blaze.Protocol;

/// <summary>Source-generated JSON for the wire (camelCase, no nulls written, a <c>type</c> discriminator on every message).</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ClientMessage))]
[JsonSerializable(typeof(ServerMessage))]
[JsonSerializable(typeof(CatalogDto))]
public sealed partial class ProtocolJsonContext : JsonSerializerContext;

public static class ProtocolJson
{
    public static string Write(ClientMessage m) => JsonSerializer.Serialize(m, ProtocolJsonContext.Default.ClientMessage);
    public static string Write(ServerMessage m) => JsonSerializer.Serialize(m, ProtocolJsonContext.Default.ServerMessage);
    public static string Write(CatalogDto c) => JsonSerializer.Serialize(c, ProtocolJsonContext.Default.CatalogDto);

    public static ClientMessage ReadClient(string json) => JsonSerializer.Deserialize(json, ProtocolJsonContext.Default.ClientMessage) ?? throw new JsonException("Empty message.");
    public static ServerMessage ReadServer(string json) => JsonSerializer.Deserialize(json, ProtocolJsonContext.Default.ServerMessage) ?? throw new JsonException("Empty message.");
    public static CatalogDto ReadCatalog(string json) => JsonSerializer.Deserialize(json, ProtocolJsonContext.Default.CatalogDto) ?? throw new JsonException("Empty catalog.");
}
