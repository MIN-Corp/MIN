using MIN.Core.Headers.Contracts.Constants;
using MIN.Core.Transport.Contracts.Constants;

namespace MIN.Core.Streaming.Contracts.Constants;

/// <summary>
/// Конфигурация для Streaming
/// </summary>
public class StreamingConstants
{
    /// <summary>
    /// Дефолтный таймаут ожидания пакета (мс)
    /// </summary>
    public const int DefaultChunkTimeoutMs = 10_000;

    /// <summary>
    /// Дефолтное время жизни потока (мс)
    /// </summary>
    public const int DefaultStreamLifetimeMs = 60_000;

    /// <summary>
    /// Размер данных одного пакета (без заголовка)
    /// </summary>
    public const int ChunkDataSize = TransportConstants.MessageBufferSize - HeadersConstants.StreamHeaderSize - HeadersConstants.EncryptionHeaderSize;

    /// <summary>
    /// Размер пакета подтверждения (маркер + StreamId + chunkIndex)
    /// </summary>
    public const int ChunkAckSize = 1 + 16 + 4;

    /// <summary>
    /// Максимальное объявленное число пакетов потока (~537 МБ при 16 КБ чанк).
    /// Защита от аллокации буфера по произвольному значению Total из заголовка
    /// </summary>
    /// <remarks>Файлы по умолчанию ограничены 100 МБ (~6.4К чанков) — запас пятикратный</remarks>
    public const int MaximumStreamChunks = 32_768;

    /// <summary>
    /// Максимум одновременно собираемых потоков на комнату.
    /// Защита от флуда уникальными StreamId с предвыделением памяти под каждый поток
    /// </summary>
    public const int MaximumConcurrentStreamsPerRoom = 32;
}
