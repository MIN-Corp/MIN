using MIN.FileTransfer.Services.Contracts.Models;

namespace MIN.FileTransfer.Services.Contracts.Interfaces;

/// <summary>
/// Сервис координации передачи файлов
/// </summary>
public interface IFileTransferService
{
    /// <summary>
    /// Зарегистрировать информацию о передаче файла
    /// </summary>
    void RegisterTransfer(TransferInfo info);

    /// <summary>
    /// Попытаться получить информацию о передаче файла
    /// </summary>
    bool TryGetTransferInfo(Guid transferId, out TransferInfo info);

    /// <summary>
    /// Удалить передачу файла из списка текущих передач
    /// </summary>
    void RemoveTransfer(Guid transferId);

    /// <summary>
    /// Получить все активные передачи файлов
    /// </summary>
    IEnumerable<TransferInfo> GetActiveTransfers();

    /// <summary>
    /// Зарегистрировать входящие метаданные файла
    /// </summary>
    void RegisterPendingMetadata(Guid transferId, string fileName);

    /// <summary>
    /// Удалить метаданные файла из реестра
    /// </summary>
    void RemoveFileMetadata(Guid fileMetadataId);

    /// <summary>
    /// Зарегистрировать информацию о файле по Id сообщения метаданных
    /// </summary>
    void RegisterFileMetadata(Guid fileMetadataId, Guid roomId, string fileName, string? originalFilePath = null);

    /// <summary>
    /// Получить информацию о файле по Id сообщения метаданных
    /// </summary>
    bool TryGetFileMetadata(Guid fileMetadataId, out FileMetadataInfo info);
}
