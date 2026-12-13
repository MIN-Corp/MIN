namespace MIN.Cli.Contracts.Interfaces;

/// <summary>
/// Текущая выбранная комната в сессии CLI
/// </summary>
public interface IRoomSelection
{
    /// <summary>
    /// Идентификатор текущей комнаты; null, если комната не выбрана
    /// </summary>
    Guid? CurrentRoomId { get; }

    /// <summary>
    /// Выбрать комнату
    /// </summary>
    void SetRoom(Guid roomId);

    /// <summary>
    /// Сбросить выбор
    /// </summary>
    void Clear();
}
