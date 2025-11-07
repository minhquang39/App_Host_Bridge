using System.Text;
using System.Text.Json;
using M3U8NativeHost;
using M3U8NativeHost.Interop;
using M3U8NativeHost.Models;
using M3U8NativeHost.NativeMessaging;
using M3U8NativeHost.Utility;

Console.InputEncoding = Encoding.UTF8;
Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

using var shutdownCts = new CancellationTokenSource();
Console.CancelKeyPress += (_, args) =>
{
    args.Cancel = true;
    shutdownCts.Cancel();
};

var configuration = HostConfiguration.Load();
HostLogger.Configure(configuration.LogFile);
var bridgeClient = new ConverterBridgeClient(configuration);

var logSerializerOptions = new JsonSerializerOptions
{
    DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
};

using var stdin = Console.OpenStandardInput();
using var stdout = Console.OpenStandardOutput();

while (!shutdownCts.IsCancellationRequested)
{
    BrowserLinkMessage? incoming;
    try
    {
        incoming = await NativeMessageProtocol.ReadAsync(stdin, shutdownCts.Token);
    }
    catch (OperationCanceledException)
    {
        break;
    }
    catch (Exception ex)
    {
        HostLogger.Log($"Failed to read native message: {ex}");
        await NativeMessageProtocol.WriteAsync(stdout, NativeHostResponse.Failure("Unable to read message payload."), shutdownCts.Token);
        continue;
    }

    if (incoming is null)
    {
        break;
    }

    try
    {
        var serialized = JsonSerializer.Serialize(incoming, logSerializerOptions);
        HostLogger.Log($"Payload received from extension: {serialized}");
        Console.Error.WriteLine($"[{DateTime.Now:HH:mm:ss}] Payload received: {serialized}");
    }
    catch (Exception ex)
    {
        HostLogger.Log($"Failed to serialize incoming payload: {ex}");
    }

    NativeHostResponse response;
    if (string.IsNullOrWhiteSpace(incoming.Url))
    {
        response = NativeHostResponse.Failure("Message is missing the url field.");
        await NativeMessageProtocol.WriteAsync(stdout, response, shutdownCts.Token);
        continue;
    }

    try
    {
        var bridgeResult = await bridgeClient.ForwardAsync(incoming, shutdownCts.Token);
        response = bridgeResult.Ok
            ? NativeHostResponse.Success(bridgeResult.Message ?? "Link forwarded to converter.")
            : NativeHostResponse.Failure(bridgeResult.Error ?? "Converter rejected the request.");
    }
    catch (OperationCanceledException)
    {
        break;
    }
    catch (Exception ex)
    {
        HostLogger.Log($"Forwarding error: {ex}");
        response = NativeHostResponse.Failure(ex.Message);
    }

    try
    {
        await NativeMessageProtocol.WriteAsync(stdout, response, shutdownCts.Token);
    }
    catch (Exception ex)
    {
        HostLogger.Log($"Failed to write response: {ex}");
        break;
    }
}
