using MIN.FileTransfer.Services.Contracts.Models.Enums;

namespace MIN.FileTransfer.Services.Contracts.Models;

/// <summary>
/// Информация о передаче файла
/// </summary>
public sealed class TransferInfo
{
    /// <summary>
    /// Идентификатор комнаты, в которую отправлено сообщение
    /// </summary>
    public Guid RoomId { get; init; }

    /// <summary>
    /// Идентификатор потока, по которому придёт файл
    /// </summary>
    public Guid TransferId { get; init; }

    /// <summary>
    /// Идентификатор сообщения файла
    /// </summary>
    public Guid FileMetadataId { get; init; }

    /// <summary>
    /// Идентификатор инициатора передачи файла
    /// </summary>
    public Guid SenderId { get; init; }

    /// <summary>
    /// Направление передачи файла
    /// </summary>
    public FileTransferDirection Direction { get; init; }

    /// <summary>
    /// Имя файла
    /// </summary>
    public string FileName { get; init; } = string.Empty;

    /// <summary>
    /// Заявленный размер файла из метаданных; null — проверка размера не выполняется
    /// </summary>
    public long? FileSize { get; init; }

    /// <summary>
    /// Источник токена отмены для остановки передачи
    /// </summary>
    public CancellationTokenSource? CancellationTokenSource { get; set; }

    /// <summary>
    /// Подписка на событие готовности файла; освобождается при удалении передачи
    /// </summary>
    public IDisposable? SubscriptionToken { get; set; }
}
