using MIN.Core.Entities.Contracts.Models;

namespace MIN.FileTransfer.Services.Contracts.Interfaces;

/// <summary>
/// Учёт квот на файлы комнаты (количество, суммарный размер)
/// </summary>
public interface IFileQuotaService
{
    /// <summary>
    /// Проверить лимиты комнаты и зарезервировать слот под входящий файл
    /// </summary>
    /// <remarks>
    /// Учитывает и сохранённые файлы, и файлы в полёте (принятые, но ещё не скачанные),
    /// поэтому несколько предложений подряд не обходят лимит.
    /// Резерв снимается автоматически по событиям завершения/ошибки передачи
    /// </remarks>
    /// <param name="roomId">Идентификатор комнаты</param>
    /// <param name="incomingFileSize">Размер входящего файла в байтах</param>
    /// <param name="fileMetadataId">Идентификатор сообщения метаданных файла</param>
    /// <param name="limits">Лимиты комнаты</param>
    /// <param name="errorMessage">Описание нарушения лимита (при отказе)</param>
    /// <returns>True, если приём файла разрешён</returns>
    bool TryReserveFileSlot(Guid roomId, long incomingFileSize, Guid fileMetadataId, RoomLimits limits, out string? errorMessage);

    /// <summary>
    /// Сбросить кеш квот комнаты
    /// </summary>
    void ClearRoom(Guid roomId);
}
