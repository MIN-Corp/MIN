namespace MIN.Core.Transport.Contracts.Constants;

/// <summary>
/// Конфигурация для Transport
/// </summary>
public static class TransportConstants
{
    /// <summary>
    /// Максимально возможное количество соединений
    /// </summary>
    public const int RoomMaximumConnectionsAmount = 254;

    /// <summary>
    /// Размер буффера для сообщений (16384 байт)
    /// </summary>
    public const int MessageBufferSize = 1024 * 16;

    /// <summary>
    /// Максимальный размер одного кадра TCP в байтах.
    /// Легитимные кадры — сообщения до MessageBufferSize и чанки потоков (~16 КБ);
    /// запас взят для будущих форматов. Защита от аллокации по произвольному префиксу длины
    /// </summary>
    public const int MaximumFrameSizeBytes = 2 * 1024 * 1024;
}
