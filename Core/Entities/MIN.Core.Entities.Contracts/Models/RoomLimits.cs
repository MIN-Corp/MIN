using MIN.Core.Entities.Contracts.Enums;

namespace MIN.Core.Entities.Contracts.Models;

/// <summary>
/// Настраиваемые ограничения комнаты, устанавливаемые хостом
/// </summary>
/// <remarks>
/// Числовое значение 0 означает отсутствие ограничения.
/// Передаётся клиентам вместе с <see cref="RoomInfo"/> и обновляется в реальном времени.
/// </remarks>
public sealed record RoomLimits
{
    /// <summary>
    /// Максимальное число попыток подключения с одного IP в минуту
    /// </summary>
    public int MaxJoinsPerMinute { get; set; }

    /// <summary>
    /// Медленный режим: минимальный интервал между отправкой сообщений одним участником, в секундах
    /// </summary>
    public int SlowModeSeconds { get; set; }

    /// <summary>
    /// Максимальная длина текста сообщения в символах
    /// </summary>
    public int MaxMessageLength { get; set; } = 4000;

    /// <summary>
    /// Максимальное количество сообщений в истории комнаты
    /// </summary>
    public int MaxHistoryMessages { get; set; } = 2000;

    /// <summary>
    /// Максимальный размер одного файла в байтах
    /// </summary>
    public long MaxFileSizeBytes { get; set; } = 100 * 1024 * 1024;

    /// <summary>
    /// Максимальный суммарный размер всех файлов комнаты в байтах
    /// </summary>
    public long MaxTotalStorageBytes { get; set; } = 1024L * 1024 * 1024;

    /// <summary>
    /// Максимальное количество файлов в комнате
    /// </summary>
    public int MaxFileCount { get; set; }

    /// <summary>
    /// Максимальное количество одновременных передач файлов
    /// </summary>
    public int MaxActiveTransfers { get; set; } = 10;

    /// <summary>
    /// Максимальное количество одновременных сессий в комнате
    /// </summary>
    public int MaxActiveSessions { get; set; }

    /// <summary>
    /// Разрешены ли голосовые звонки
    /// </summary>
    public bool CallsAllowed { get; set; } = true;

    /// <summary>
    /// Разрешена ли демонстрация экрана
    /// </summary>
    public bool ScreenDemoAllowed { get; set; } = true;

    /// <summary>
    /// Качество демонстрации экрана
    /// </summary>
    public RoomScreenDemoQuality ScreenDemoQuality { get; set; } = RoomScreenDemoQuality.Medium;
}
