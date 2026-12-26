using MIN.Core.Headers.Contracts.Enums;
using MIN.Core.Streaming.Contracts.Constants;

namespace MIN.Core.Streaming.Contracts.Models;

/// <summary>
/// Состояние собираемого потока
/// </summary>
public sealed class MessageStream : IDisposable
{
    private readonly FileStream? fileStream;
    private readonly string? tempFilePath;
    private readonly HashSet<int> receivedIndices = [];
    private readonly Dictionary<int, byte[]> receivedChunks = [];
    private readonly object lockObj = new();
    private long totalDataSize;
    private bool disposed;

    /// <summary>
    /// Идентификатор потока
    /// </summary>
    public Guid Id { get; }

    /// <summary>
    /// Идентификатор комнаты
    /// </summary>
    public Guid RoomId { get; }

    /// <summary>
    /// Идентификатор соединения отправителя
    /// </summary>
    public Guid ConnectionId { get; }

    /// <summary>
    /// Нужно ли отправлять ACK
    /// </summary>
    public bool RequiresAcks { get; }

    /// <summary>
    /// Содержит ли поток сырые байтовые данные (не JSON)
    /// </summary>
    public bool IsRawPayload { get; }

    /// <summary>
    /// Ожидаемое количество пакетов
    /// </summary>
    private int ExpectedChunks { get; }

    /// <summary>
    /// Уже получено пакетов
    /// </summary>
    private int GottenChunks { get; set; }

    /// <summary>
    /// Сколько полезных байт уже записано
    /// </summary>
    public long TotalDataSize
    {
        get
        {
            lock (lockObj)
            {
                return totalDataSize;
            }
        }
    }

    /// <summary>
    /// Время создания потока
    /// </summary>
    public DateTime CreatedAt { get; }

    /// <summary>
    /// Время последнего полученного пакета
    /// </summary>
    public DateTime LastChunkReceivedAt { get; set; }

    /// <summary>
    /// Завершён ли поток
    /// </summary>
    private bool IsComplete { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="MessageStream"/>
    /// </summary>
    public MessageStream(Guid streamId, Guid roomId, Guid connectionId, int expectedChunks, bool requiresAcks, bool isRawPayload = false)
    {
        Id = streamId;
        RoomId = roomId;
        ConnectionId = connectionId;
        ExpectedChunks = expectedChunks;
        RequiresAcks = requiresAcks;
        IsRawPayload = isRawPayload;
        CreatedAt = DateTime.UtcNow;
        LastChunkReceivedAt = CreatedAt;

        if (!isRawPayload)
        {
            return;
        }

        tempFilePath = Path.Combine(Path.GetTempPath(), $"min_stream_{Guid.NewGuid()}");
        fileStream = new FileStream(tempFilePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 81920);
        totalDataSize = 0;
    }

    /// <summary>
    /// Добавляет пакет в буфер
    /// </summary>
    public byte[]? AddChunk(StreamChunk chunk)
    {
        lock (lockObj)
        {
            if (disposed || IsComplete)
            {
                return null;
            }

            if (chunk.Index < 0 || chunk.Index >= ExpectedChunks)
            {
                throw new InvalidDataException(
                    $"Поток {Id} получил пакет с индексом {chunk.Index} вне диапазона 0..{ExpectedChunks - 1}");
            }

            if (!receivedIndices.Add(chunk.Index))
            {
                return null;
            }

            if (IsRawPayload && fileStream != null)
            {
                fileStream.Position = (long)chunk.Index * StreamingConstants.ChunkDataSize;
                fileStream.Write(chunk.Data.Span);
            }
            else
            {
                receivedChunks[chunk.Index] = chunk.Data.ToArray();
            }

            totalDataSize += chunk.Data.Length;

            LastChunkReceivedAt = DateTime.UtcNow;
            GottenChunks++;

            if (!chunk.Flags.HasFlag(StreamChunkFlags.End))
            {
                return null;
            }

            if (chunk.Index != ExpectedChunks - 1)
            {
                throw new InvalidOperationException(
                    $"Поток {Id} завершён с неверным индексом. Ожидался {ExpectedChunks - 1}, получен {chunk.Index}");
            }

            if (GottenChunks != ExpectedChunks)
            {
                throw new InvalidDataException(
                    $"Поток {Id} завершён без всех пакетов: получено {GottenChunks} из {ExpectedChunks}");
            }

            IsComplete = true;

            if (!IsRawPayload || fileStream == null)
            {
                return AssembleFromChunks();
            }

            fileStream.SetLength(totalDataSize);
            fileStream.Dispose();
            return [];

        }
    }

    /// <summary>
    /// Собрать итоговое сообщение из полученных пакетов (вызывается один раз при завершении)
    /// </summary>
    private byte[] AssembleFromChunks()
    {
        var result = new byte[totalDataSize];
        var written = 0;

        for (var index = 0; index < ExpectedChunks; index++)
        {
            if (!receivedChunks.TryGetValue(index, out var data))
            {
                continue;
            }

            data.CopyTo(result, written);
            written += data.Length;
        }

        return result;
    }

    /// <summary>
    /// Получить путь к временному файлу (только для raw payload)
    /// </summary>
    public string? GetTempFilePath() => tempFilePath;

    /// <inheritdoc/>
    public void Dispose()
    {
        if (disposed)
        {
            return;
        }
        disposed = true;
        fileStream?.Dispose();

        if (tempFilePath == null || !File.Exists(tempFilePath))
        {
            return;
        }

        try
        {
            File.Delete(tempFilePath);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
