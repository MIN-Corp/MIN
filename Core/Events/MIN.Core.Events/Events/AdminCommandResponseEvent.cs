using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Contracts.Models;

namespace MIN.Core.Events.Events;

/// <summary>
/// Хост вернул результат выполнения удалённой команды администратора
/// </summary>
public sealed record AdminCommandResponseEvent : BaseEvent, IRoomScopedEvent
{
    /// <inheritdoc />
    public Guid RoomId { get; init; }

    /// <summary>
    /// Выполненная команда
    /// </summary>
    public required string Command { get; init; }

    /// <summary>
    /// Вывод команды или причина отказа
    /// </summary>
    public required string Output { get; init; }

    /// <summary>
    /// Успешно ли выполнилась команда
    /// </summary>
    public bool IsSuccess { get; init; }
}
