using MIN.Core.Entities.Contracts.Models;

namespace MIN.FileTransfer.Services.Contracts.Interfaces;

/// <summary>
/// Учёт квот на файлы комнаты (количество, суммарный размер)
/// </summary>
public interface IFileQuotaService
{
    /// <summary>
    /// Проверить, разрешён ли приём файла по лимитам комнаты
    /// </summary>
    /// <param name="roomId">Идентификатор комнаты</param>
    /// <param name="incomingFileSize">Размер входящего файла в байтах</param>
    /// <param name="limits">Лимиты комнаты</param>
    /// <param name="errorMessage">Описание нарушения лимита (при отказе)</param>
    /// <returns>True, если приём файла разрешён</returns>
    bool TryCheckFileAllowed(Guid roomId, long incomingFileSize, RoomLimits limits, out string? errorMessage);

    /// <summary>
    /// Сбросить кеш квот комнаты
    /// </summary>
    void ClearRoom(Guid roomId);
}
