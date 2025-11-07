using System.Text.Json.Serialization;

namespace M3U8NativeHost.Models;

internal sealed class BridgeResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; init; }

    [JsonPropertyName("message")]
    public string? Message { get; init; }

    [JsonPropertyName("error")]
    public string? Error { get; init; }

    public static BridgeResponse Success(string? message = null) => new()
    {
        Ok = true,
        Message = message
    };

    public static BridgeResponse Failure(string? message = null) => new()
    {
        Ok = false,
        Error = string.IsNullOrWhiteSpace(message) ? "Bridge request failed." : message
    };
}
