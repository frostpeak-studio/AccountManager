using System.Buffers.Binary;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace AccountManager.Contracts;

public static class PipeFraming
{
    private const int MaxFrameBytes = 16 * 1024 * 1024;

    public static async Task WriteMessageAsync<T>(
        Stream stream,
        T payload,
        JsonTypeInfo<T> jsonTypeInfo,
        CancellationToken cancellationToken = default)
    {
        var jsonBytes = JsonSerializer.SerializeToUtf8Bytes(payload, jsonTypeInfo);
        if (jsonBytes.Length > MaxFrameBytes)
        {
            throw new InvalidOperationException($"IPC frame size {jsonBytes.Length} exceeds limit.");
        }

        var header = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(header, jsonBytes.Length);
        await stream.WriteAsync(header, cancellationToken).ConfigureAwait(false);
        await stream.WriteAsync(jsonBytes, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    public static async Task<T?> ReadMessageAsync<T>(
        Stream stream,
        JsonTypeInfo<T> jsonTypeInfo,
        CancellationToken cancellationToken = default)
    {
        var header = new byte[4];
        if (!await ReadExactAsync(stream, header, cancellationToken).ConfigureAwait(false))
        {
            return default;
        }

        var length = BinaryPrimitives.ReadInt32LittleEndian(header);
        if (length <= 0 || length > MaxFrameBytes)
        {
            throw new InvalidDataException($"Invalid IPC frame length: {length}.");
        }

        var payload = new byte[length];
        if (!await ReadExactAsync(stream, payload, cancellationToken).ConfigureAwait(false))
        {
            throw new EndOfStreamException("Unexpected EOF while reading IPC frame payload.");
        }

        return JsonSerializer.Deserialize(payload, jsonTypeInfo);
    }

    private static async Task<bool> ReadExactAsync(Stream stream, byte[] buffer, CancellationToken cancellationToken)
    {
        var totalRead = 0;
        while (totalRead < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(totalRead), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                if (totalRead == 0)
                {
                    return false;
                }

                throw new EndOfStreamException("Unexpected EOF in middle of IPC frame.");
            }

            totalRead += read;
        }

        return true;
    }
}
