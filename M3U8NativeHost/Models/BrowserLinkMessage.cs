using System.Text.Json.Serialization;

namespace M3U8NativeHost.Models;

internal sealed class BrowserLinkMessage
{
    [JsonPropertyName("url")]
    public string? Url { get; set; }

    [JsonPropertyName("tabTitle")]
    public string? TabTitle { get; set; }

    [JsonPropertyName("pageUrl")]
    public string? PageUrl { get; set; }

    [JsonPropertyName("detectedAt")]
    public long? DetectedAt { get; set; }

    [JsonPropertyName("previewImage")]
    public string? PreviewImage { get; set; }
}
