using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Contracts.Models;

namespace MIN.Core.Events.Events;

/// <summary>
/// Хост изменил роль участника комнаты
/// </summary>
public sealed record ParticipantRoleChangedEvent : BaseEvent, IRoomScopedEvent
{
    /// <inheritdoc />
    public Guid RoomId { get; init; }

    /// <summary>
    /// Идентификатор участника, чья роль изменилась
    /// </summary>
    public Guid ParticipantId { get; init; }

    /// <summary>
    /// Новая роль участника
    /// </summary>
    public ParticipantRole NewRole { get; init; }
}
