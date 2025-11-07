using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using M3U8NativeHost.Models;
using M3U8NativeHost.Utility;

namespace M3U8NativeHost.Interop;

internal sealed class ConverterBridgeClient
{
    private readonly HostConfiguration _configuration;
    private readonly JsonSerializerOptions _serializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public ConverterBridgeClient(HostConfiguration configuration)
    {
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
    }

    public async Task<BridgeResponse> ForwardAsync(BrowserLinkMessage message, CancellationToken cancellationToken)
    {
        if (message is null)
        {
            throw new ArgumentNullException(nameof(message));
        }

        var attempt = 0;
        Exception? lastError = null;

        while (attempt < 2)
        {
            attempt++;
            try
            {
                return await SendAsync(message, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex) when (IsTransient(ex) && attempt < 2)
            {
                lastError = ex;
                HostLogger.Log($"Bridge attempt failed, retrying: {ex.Message}");
                await EnsureConverterRunningAsync(cancellationToken).ConfigureAwait(false);
                if (_configuration.LaunchWaitMilliseconds > 0)
                {
                    await Task.Delay(_configuration.LaunchWaitMilliseconds, cancellationToken).ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                lastError = ex;
                break;
            }
        }

        var messageText = lastError?.Message ?? "Failed to communicate with converter application.";
        return BridgeResponse.Failure(messageText);
    }

    private async Task<BridgeResponse> SendAsync(BrowserLinkMessage message, CancellationToken cancellationToken)
    {
        using var client = new NamedPipeClientStream(".", _configuration.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await client.ConnectAsync(_configuration.ConnectTimeoutMilliseconds, cancellationToken).ConfigureAwait(false);

        using var writer = new StreamWriter(client, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
        using var reader = new StreamReader(client, new UTF8Encoding(false), leaveOpen: true);

        var request = new BridgeRequest(message);
        var payload = JsonSerializer.Serialize(request, _serializerOptions);
        await writer.WriteLineAsync(payload).ConfigureAwait(false);

        using var responseCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        responseCts.CancelAfter(_configuration.ResponseTimeoutMilliseconds);

        string? responseLine;
        try
        {
            responseLine = await reader.ReadLineAsync(responseCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException("Timed out waiting for converter response.");
        }

        if (responseLine is null)
        {
            throw new InvalidDataException("Converter returned an empty response.");
        }

        var response = JsonSerializer.Deserialize<BridgeResponse>(responseLine, _serializerOptions);
        return response ?? BridgeResponse.Failure("Failed to parse converter response.");
    }

    private async Task EnsureConverterRunningAsync(CancellationToken cancellationToken)
    {
        var exePath = _configuration.ConverterPath;
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
        {
            throw new FileNotFoundException("Converter application was not found. Configure converterPath in appsettings.json.", exePath);
        }

        if (IsProcessActive(exePath))
        {
            return;
        }

        HostLogger.Log($"Launching converter application: {exePath}");

        var startInfo = new ProcessStartInfo
        {
            FileName = exePath,
            UseShellExecute = true
        };

        foreach (var argument in _configuration.ConverterArguments)
        {
            if (!string.IsNullOrWhiteSpace(argument))
            {
                startInfo.ArgumentList.Add(argument);
            }
        }

        var launchedProcess = Process.Start(startInfo);
        if (launchedProcess is null)
        {
            throw new InvalidOperationException("Unable to start the converter application process.");
        }

        if (_configuration.LaunchWaitMilliseconds > 0)
        {
            await Task.Delay(_configuration.LaunchWaitMilliseconds, cancellationToken).ConfigureAwait(false);
        }
    }

    private static bool IsProcessActive(string exePath)
    {
        try
        {
            var processName = Path.GetFileNameWithoutExtension(exePath);
            if (string.IsNullOrWhiteSpace(processName))
            {
                return false;
            }

            return Process.GetProcessesByName(processName).Any();
        }
        catch
        {
            return false;
        }
    }

    private static bool IsTransient(Exception exception) =>
        exception is IOException or TimeoutException or InvalidOperationException;
}
