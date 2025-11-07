using System.Text.Json.Serialization;

namespace M3U8NativeHost.Models;

internal sealed class NativeHostResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; init; }

    [JsonPropertyName("message")]
    public string? Message { get; init; }

    [JsonPropertyName("error")]
    public string? Error { get; init; }

    public static NativeHostResponse Success(string message) => new()
    {
        Ok = true,
        Message = message
    };

    public static NativeHostResponse Failure(string? message = null) => new()
    {
        Ok = false,
        Error = string.IsNullOrWhiteSpace(message) ? "Host failed to process request." : message
    };
}
