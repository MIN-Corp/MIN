using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Events;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Messaging.Stateless.RoomRelated.ParticipantRelated;
using MIN.Core.Services.Contracts.Interfaces.Messaging;
using MIN.Core.Services.Contracts.Interfaces.Persistence;
using MIN.Core.Services.Contracts.Interfaces.Roles;
using MIN.Core.Stores.Contracts.Interfaces;

namespace MIN.Core.Services.Roles;

/// <inheritdoc cref="IRoleService"/>
public class RoleService : IRoleService
{
    private readonly IRoomStore roomStore;
    private readonly IRoomFactory roomFactory;
    private readonly IRoomPersistenceService persistenceService;
    private readonly IMessageRouter messageRouter;
    private readonly IIdentityService identityService;
    private readonly IEventBus eventBus;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="RoleService"/>
    /// </summary>
    public RoleService(IRoomStore roomStore,
        IRoomFactory roomFactory,
        IRoomPersistenceService persistenceService,
        IMessageRouter messageRouter,
        IIdentityService identityService,
        IEventBus eventBus)
    {
        this.roomStore = roomStore;
        this.roomFactory = roomFactory;
        this.persistenceService = persistenceService;
        this.messageRouter = messageRouter;
        this.identityService = identityService;
        this.eventBus = eventBus;
    }

    ParticipantRole IRoleService.GetRole(Guid roomId, Guid participantId)
        => roomStore.TryGetRoom(roomId, out var room)
            && room.LocalRoomSettings.ParticipantRoles.TryGetValue(participantId, out var role)
                ? role
                : ParticipantRole.Member;

    async Task<bool> IRoleService.SetRoleAsync(Guid roomId, Guid participantId, ParticipantRole role,
        CancellationToken cancellationToken)
    {
        if (!roomStore.TryGetRoom(roomId, out var room)
            || !roomFactory.TryGetContext(roomId, out var context)
            || !context!.Participants.TryGetParticipantById(participantId, out var participant))
        {
            return false;
        }

        var currentRole = GetStoredRole(room, participantId);
        if (currentRole == role)
        {
            return true;
        }

        if (role == ParticipantRole.Member)
        {
            room.LocalRoomSettings.ParticipantRoles.Remove(participantId);
        }
        else
        {
            room.LocalRoomSettings.ParticipantRoles[participantId] = role;
        }

        var updated = participant! with { Role = role };
        context.Participants.UpdateParticipant(participantId, updated);

        persistenceService.MarkDirty(roomId);

        await messageRouter.RouteAsync(new ParticipantUpdatedMessage
        {
            NewParticipant = updated,
        }, roomId, identityService.SelfParticipant.Id, cancellationToken: cancellationToken);

        await eventBus.PublishAsync(new ParticipantRoleChangedEvent
        {
            RoomId = roomId,
            ParticipantId = participantId,
            NewRole = role,
        }, cancellationToken);

        return true;
    }

    private static ParticipantRole GetStoredRole(Room room, Guid participantId)
        => room.LocalRoomSettings.ParticipantRoles.GetValueOrDefault(participantId, ParticipantRole.Member);
}
