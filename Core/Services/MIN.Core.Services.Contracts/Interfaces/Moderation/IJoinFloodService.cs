namespace MIN.Core.Services.Contracts.Interfaces.Moderation;

/// <summary>
/// Учёт частоты попыток подключения по IP для защиты от флуда подключениями
/// </summary>
public interface IJoinFloodService
{
    /// <summary>
    /// Зарегистрировать попытку подключения с IP и проверить, не превышен ли лимит
    /// </summary>
    /// <remarks>Скользящее окно: попытки старше window не учитываются</remarks>
    /// <param name="roomId">Идентификатор комнаты</param>
    /// <param name="ip">IP-адрес подключения</param>
    /// <param name="window">Длительность окна (обычно 1 минута)</param>
    /// <param name="maxAttempts">Максимум попыток за окно (0 — без ограничения)</param>
    /// <param name="retryAfter">Время до освобождения слота (при отказе)</param>
    /// <returns>True, если попытка разрешена</returns>
    bool TryRegisterJoinAttempt(Guid roomId, string ip, TimeSpan window, int maxAttempts, out TimeSpan retryAfter);

    /// <summary>
    /// Очистить состояние комнаты
    /// </summary>
    void ClearRoom(Guid roomId);
}
