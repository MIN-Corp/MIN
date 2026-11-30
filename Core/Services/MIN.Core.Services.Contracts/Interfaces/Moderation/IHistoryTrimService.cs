namespace MIN.Core.Services.Contracts.Interfaces.Moderation;

/// <summary>
/// Автоматическое скашивание истории сообщений при превышении лимита комнаты
/// </summary>
public interface IHistoryTrimService
{
    /// <summary>
    /// Удалить самые старые сообщения, если количество в истории превысило лимит комнаты
    /// </summary>
    /// <remarks>
    /// Работает только на стороне хоста; удаление выполняется через MessageDeleteMessage
    /// поэтому клиенты получают стандартные события удаления
    /// </remarks>
    /// <param name="roomId">Идентификатор комнаты</param>
    /// <param name="cancellationToken">Токен отмены</param>
    Task TrimIfNeededAsync(Guid roomId, CancellationToken cancellationToken = default);
}
