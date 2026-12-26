namespace MIN.Core.Services.Contracts.Interfaces.Moderation;

/// <summary>
/// Учёт медленного режима (slow mode) для комнат
/// </summary>
public interface ISlowModeService
{
    /// <summary>
    /// Попытаться занять слот на действие участника с учётом таймера
    /// </summary>
    /// <remarks>
    /// При отказе слот не занимает; состояние по каждой комнате и участнику отдельное
    /// </remarks>
    /// <param name="roomId">Идентификатор комнаты</param>
    /// <param name="participantId">Идентификатор участника</param>
    /// <param name="cooldown">Минимальный интервал между действиями</param>
    /// <param name="remaining">Время до следующей разрешённой попытки (при отказе)</param>
    /// <returns>True, если действие разрешено</returns>
    bool TryAcquire(Guid roomId, Guid participantId, TimeSpan cooldown, out TimeSpan remaining);

    /// <summary>
    /// Очистить состояние медленного режима комнаты
    /// </summary>
    void ClearRoom(Guid roomId);

    /// <summary>
    /// Сбросить таймер медленного режима участника (например, при выходе из комнаты)
    /// </summary>
    void ClearParticipant(Guid roomId, Guid participantId);
}
