using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Messaging.Stateless.RoomRelated.Admin;
using MIN.Core.Services.Contracts.Interfaces.Messaging;
using MIN.Core.Services.Contracts.Interfaces.Roles;
using MIN.Core.Stores.Contracts.Interfaces;

namespace MIN.Core.Services.Roles;

/// <inheritdoc cref="IAdminCommandService"/>
public class AdminCommandService : IAdminCommandService
{
    private readonly IMessageRouter messageRouter;
    private readonly IIdentityService identityService;
    private readonly IRoomStore roomStore;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="AdminCommandService"/>
    /// </summary>
    public AdminCommandService(IMessageRouter messageRouter, IIdentityService identityService, IRoomStore roomStore)
    {
        this.messageRouter = messageRouter;
        this.identityService = identityService;
        this.roomStore = roomStore;
    }

    async Task IAdminCommandService.SendCommandAsync(Guid roomId, string command, CancellationToken cancellationToken)
    {
        var selfId = identityService.SelfParticipant.Id;
        var hostId = roomStore.GetRoomHostParticipantId(roomId);

        await messageRouter.RouteAsync(new AdminCommandMessage
        {
            SenderId = selfId,
            RecipientId = hostId,
            Command = command,
        }, roomId, selfId, cancellationToken: cancellationToken);
    }
}
