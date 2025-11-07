using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
namespace M3U8NativeHost;

internal sealed record HostConfiguration
{
    private const string DefaultPipeName = "m3u8_converter_bridge";

    [JsonPropertyName("pipeName")]
    public string PipeName { get; init; } = DefaultPipeName;

    [JsonPropertyName("converterPath")]
    public string? ConverterPath { get; init; }

    [JsonPropertyName("converterArguments")]
    public string[] ConverterArguments { get; init; } = Array.Empty<string>();

    [JsonPropertyName("connectTimeoutMilliseconds")]
    public int ConnectTimeoutMilliseconds { get; init; } = 7000;

    [JsonPropertyName("responseTimeoutMilliseconds")]
    public int ResponseTimeoutMilliseconds { get; init; } = 15000;

    [JsonPropertyName("launchWaitMilliseconds")]
    public int LaunchWaitMilliseconds { get; init; } = 1200;

    [JsonPropertyName("logFile")]
    public string? LogFile { get; init; }

    public static HostConfiguration Load()
    {
        var fromFile = TryLoadFromFile();
        var configuration = fromFile ?? new HostConfiguration();
        configuration = configuration.ApplyEnvironmentOverrides();
        return configuration.ResolveDefaults();
    }

    private static HostConfiguration? TryLoadFromFile()
    {
        try
        {
            var configPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            if (!File.Exists(configPath))
            {
                return null;
            }

            using var stream = File.OpenRead(configPath);
            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                AllowTrailingCommas = true
            };
            return JsonSerializer.Deserialize<HostConfiguration>(stream, options);
        }
        catch
        {
            return null;
        }
    }

    private HostConfiguration ApplyEnvironmentOverrides()
    {
        var configuration = this;

        var pipeName = Environment.GetEnvironmentVariable("M3U8_NATIVE_PIPE_NAME");
        if (!string.IsNullOrWhiteSpace(pipeName))
        {
            configuration = configuration with { PipeName = pipeName };
        }

        var converter = Environment.GetEnvironmentVariable("M3U8_CONVERTER_PATH");
        if (!string.IsNullOrWhiteSpace(converter))
        {
            configuration = configuration with { ConverterPath = converter };
        }

        var logPath = Environment.GetEnvironmentVariable("M3U8_NATIVE_LOG");
        if (!string.IsNullOrWhiteSpace(logPath))
        {
            configuration = configuration with { LogFile = logPath };
        }

        return configuration;
    }

    private HostConfiguration ResolveDefaults()
    {
        var converterPath = ConverterPath;
        if (string.IsNullOrWhiteSpace(converterPath))
        {
            converterPath = ConverterPathResolver.TryResolve(AppContext.BaseDirectory);
        }
        else
        {
            converterPath = ConverterPathResolver.Normalize(converterPath);
        }

        return this with
        {
            ConverterPath = converterPath,
            PipeName = string.IsNullOrWhiteSpace(PipeName) ? DefaultPipeName : PipeName,
            ConnectTimeoutMilliseconds = Clamp(ConnectTimeoutMilliseconds, 1000, 60000),
            ResponseTimeoutMilliseconds = Clamp(ResponseTimeoutMilliseconds, 1000, 60000),
            LaunchWaitMilliseconds = Clamp(LaunchWaitMilliseconds, 0, 60000)
        };
    }

    private static int Clamp(int value, int min, int max) => Math.Min(Math.Max(value, min), max);

    private static class ConverterPathResolver
    {
        private static readonly string[] RelativeCandidates =
        {
            Path.Combine("..", "App", "publish", "M3U8ConverterApp.exe"),
            Path.Combine("..", "App", "M3U8ConverterApp", "bin", "Release", "net8.0-windows", "win-x64", "M3U8ConverterApp.exe"),
            Path.Combine("..", "App", "M3U8ConverterApp", "bin", "Release", "net8.0-windows", "M3U8ConverterApp.exe"),
            Path.Combine("..", "App", "M3U8ConverterApp", "bin", "Debug", "net8.0-windows", "M3U8ConverterApp.exe")
        };

        internal static string? TryResolve(string baseDirectory)
        {
            foreach (var relative in RelativeCandidates)
            {
                var candidate = Normalize(Path.Combine(baseDirectory, relative));
                if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        internal static string? Normalize(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            var expanded = Environment.ExpandEnvironmentVariables(path);

            try
            {
                return Path.GetFullPath(expanded);
            }
            catch
            {
                return expanded;
            }
        }
    }
}
