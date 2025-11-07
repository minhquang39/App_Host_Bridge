using System.Buffers;
using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using M3U8NativeHost.Models;

namespace M3U8NativeHost.NativeMessaging;

internal static class NativeMessageProtocol
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static async Task<BrowserLinkMessage?> ReadAsync(Stream input, CancellationToken cancellationToken)
    {
        var lengthBuffer = ArrayPool<byte>.Shared.Rent(sizeof(int));
        try
        {
            if (!await TryReadExactAsync(input, lengthBuffer, 0, sizeof(int), cancellationToken).ConfigureAwait(false))
            {
                return null;
            }

            var length = BinaryPrimitives.ReadInt32LittleEndian(lengthBuffer);
            if (length <= 0 || length > 1_048_576)
            {
                throw new InvalidDataException($"Invalid message length: {length}");
            }

            var payloadBuffer = ArrayPool<byte>.Shared.Rent(length);
            try
            {
                if (!await TryReadExactAsync(input, payloadBuffer, 0, length, cancellationToken).ConfigureAwait(false))
                {
                    throw new EndOfStreamException("Unexpected end of stream while reading native message payload.");
                }

                var json = Encoding.UTF8.GetString(payloadBuffer, 0, length);
                return JsonSerializer.Deserialize<BrowserLinkMessage>(json, SerializerOptions);
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(payloadBuffer);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(lengthBuffer);
        }
    }

    public static async Task WriteAsync(Stream output, NativeHostResponse response, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(response, SerializerOptions);
        var payload = Encoding.UTF8.GetBytes(json);
        var lengthBuffer = BitConverter.GetBytes(payload.Length);

        await output.WriteAsync(lengthBuffer.AsMemory(0, lengthBuffer.Length), cancellationToken).ConfigureAwait(false);
        await output.WriteAsync(payload.AsMemory(0, payload.Length), cancellationToken).ConfigureAwait(false);
        await output.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<bool> TryReadExactAsync(Stream stream, byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        var totalRead = 0;
        while (totalRead < count)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset + totalRead, count - totalRead), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                return totalRead != 0;
            }

            totalRead += read;
        }

        return true;
    }
}
