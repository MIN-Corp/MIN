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
    ///  /// <param name="protectedMessageId">
    /// Идентификатор только что добавленного сообщения — оно не подлежит удалению
    /// в этом вызове (иначе удаление уйдёт клиентам раньше самого сообщения)
    /// </param>
    Task TrimIfNeededAsync(Guid roomId, Guid? protectedMessageId = null, CancellationToken cancellationToken = default);
}
