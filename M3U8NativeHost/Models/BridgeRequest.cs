using System.Text.Json.Serialization;

namespace M3U8NativeHost.Models;

internal sealed class BridgeRequest
{
    public BridgeRequest(BrowserLinkMessage source)
    {
        Url = source.Url?.Trim();
        TabTitle = source.TabTitle;
        PageUrl = source.PageUrl;
        DetectedAt = source.DetectedAt;
        PreviewImage = source.PreviewImage;
    }

    [JsonPropertyName("type")]
    public string Type { get; init; } = "enqueue-link";

    [JsonPropertyName("url")]
    public string? Url { get; init; }

    [JsonPropertyName("tabTitle")]
    public string? TabTitle { get; init; }

    [JsonPropertyName("pageUrl")]
    public string? PageUrl { get; init; }

    [JsonPropertyName("detectedAt")]
    public long? DetectedAt { get; init; }

    [JsonPropertyName("previewImage")]
    public string? PreviewImage { get; init; }

    [JsonPropertyName("source")]
    public string Source { get; init; } = "browser-extension";
}
