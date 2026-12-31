using MIN.Core.Cryptography.Contracts.Interfaces;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Events;
using MIN.Core.Handlers.Contracts.Base;
using MIN.Core.Handlers.Contracts.Constants;
using MIN.Core.Handlers.Contracts.Exceptions;
using MIN.Core.Handlers.Contracts.Models;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Messaging.RoomRelated.ParticipantRelated;
using MIN.Core.Messaging.Stateless.RoomRelated.Join;
using MIN.Core.Messaging.Stateless.RoomRelated.RoomInfo;
using MIN.Core.Services.Contracts.Interfaces.Moderation;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Helpers.Contracts.Interfaces;

namespace MIN.Core.Handlers.Handlers;

internal sealed class ParticipantJoinHandler : BaseHandler
{
    private readonly IRoomStore roomStore;
    private readonly IPasswordHasher passwordHasher;
    private readonly IIdentityService identityService;
    private readonly IEventBus eventBus;
    private readonly IBanService banService;
    private readonly IJoinFloodService joinFloodService;

    public ParticipantJoinHandler(IRoomStore roomStore,
        IPasswordHasher passwordHasher,
        IIdentityService identityService,
        IEventBus eventBus,
        IBanService banService,
        IJoinFloodService joinFloodService,
        ILoggerProvider logger) : base(logger)
    {
        this.roomStore = roomStore;
        this.passwordHasher = passwordHasher;
        this.identityService = identityService;
        this.eventBus = eventBus;
        this.banService = banService;
        this.joinFloodService = joinFloodService;
    }

    public override IEnumerable<MessageTypeTag> HandledTypes
        => [MessageTypeTag.RoomJoinRequest, MessageTypeTag.RoomJoinResponse,
            MessageTypeTag.ParticipantJoined, MessageTypeTag.ParticipantAccepted,
            MessageTypeTag.RoomJoinRejectAck];

    protected override async Task<HandlerResult> HandleAsync(IMessage message, MessageContext context)
    {
        switch (message)
        {
            case RoomJoinRequestMessage roomJoinRequestMessage:
                var room = roomStore.GetRoom(context.RoomContext.RoomId);

                if (room.LocalRoomSettings.PasswordHash is { } expectedHash
                    && !passwordHasher.VerifyVerifier(roomJoinRequestMessage.PasswordHash, expectedHash))
                {
                    return HandlerResult.WithErrorHandled(RoomPasswordConstants.WrongPasswordMessage, critical: true, kickParticipant: false);
                }

                if (banService.TryGetActiveBan(context.RoomContext.RoomId, roomJoinRequestMessage.SenderId, out var ban))
                {
                    return HandlerResult.WithErrorHandled(ban.GetBanMessage(), critical: true);
                }

                if (context.RoomContext.Connections.TryGetConnectionIp(context.ConnectionId, out var ip)
                    && banService.TryGetActiveBanByIp(context.RoomContext.RoomId, ip, out var ipBan))
                {
                    return HandlerResult.WithErrorHandled(ipBan.GetBanMessage(), critical: true);
                }

                var joinLimits = room.Limits ?? new RoomLimits();

                if (joinLimits.MaxJoinsPerMinute > 0
                    && context.RoomContext.Connections.TryGetConnectionIp(context.ConnectionId, out var joinIp)
                    && !joinFloodService.TryRegisterJoinAttempt(context.RoomContext.RoomId, joinIp,
                        TimeSpan.FromSeconds(60), joinLimits.MaxJoinsPerMinute, out var retryAfter))
                {
                    return HandlerResult.WithErrorHandled(
                        $"Слишком много попыток подключения. Повторите через {Math.Ceiling(retryAfter.TotalSeconds)} сек.",
                        critical: true, kickParticipant: false);
                }

                if (room.LocalRoomSettings.PendingKickParticipantIds.Remove(roomJoinRequestMessage.SenderId, out var reason))
                {
                    return HandlerResult.WithErrorHandled(reason, critical: true);
                }

                var isReturning = context.RoomContext.Participants.TryGetParticipantById(roomJoinRequestMessage.SenderId, out var existing)
                    && existing?.CurrentStatus == OnlineStatus.Offline;

                return isReturning switch
                {
                    false when room.IsFull => HandlerResult.WithErrorHandled("Комната заполнена. Попробуйте позже.", critical: true),
                    false when existing != null => HandlerResult.WithErrorHandled("Такой участник в ней уже присутствует. Попробуйте позже.",
                        critical: true, kickParticipant: false),
                    _ => HandlerResult.WithResponse(new RoomJoinResponseMessage())
                };

            case RoomJoinResponseMessage _:
                return HandlerResult.WithResponse(new ParticipantJoinedMessage()
                {
                    Participant = new Participant(identityService.SelfParticipant),
                });

            case ParticipantJoinedMessage participantJoinedMessage:
                LogInfo($"Участник {participantJoinedMessage.Participant.Name} зашёл в комнату с id {context.RoomContext.RoomId}");

                var isRejoin = context.RoomContext.Participants.TryGetParticipantById(participantJoinedMessage.Participant.Id, out var participant);

                if (isRejoin)
                {
                    participant!.CurrentStatus = OnlineStatus.Online;
                    participant.Name = participantJoinedMessage.Participant.Name;

                    // Роль назначает только хост: восстанавливаем её из сохранённых настроек
                    if (context.Role == Role.Host)
                    {
                        var restoredRole = ParticipantRole.Member;

                        if (roomStore.TryGetRoom(context.RoomContext.RoomId, out var hostedRoom)
                            && hostedRoom.LocalRoomSettings.ParticipantRoles.TryGetValue(participant.Id, out var storedRole))
                        {
                            restoredRole = storedRole;
                        }

                        participant.Role = restoredRole;
                        participantJoinedMessage.Participant.Role = restoredRole;
                    }
                    else
                    {
                        participant.Role = participantJoinedMessage.Participant.Role;
                    }
                }
                else
                {
                    // Роль назначает только хост: обрезаем заявленную клиентом роль
                    // до рассылки, чтобы все участники увидели корректное значение
                    if (context.Role == Role.Host)
                    {
                        participantJoinedMessage.Participant.Role = ParticipantRole.Member;
                    }

                    context.RoomContext.Participants.AddParticipant(participantJoinedMessage.Participant);
                    context.RoomContext.Messages.AddMessage(message);
                }

                await eventBus.PublishAsync(new ParticipantJoinedEvent()
                {
                    RoomId = context.RoomContext.RoomId,
                    Message = participantJoinedMessage,
                    IsRejoin = isRejoin,
                }, context.CancellationToken);

                if (context.Role == Role.Host)
                {
                    return HandlerResult.WithResponse(new ParticipantAcceptedMessage());
                }

                return HandlerResult.Success();

            case ParticipantAcceptedMessage _:
                return HandlerResult.WithResponse(new RoomInfoRequestMessage()
                {
                    IsRejoin = context.RoomContext.Messages.GetFirstMessage() != null
                });

            default:
                throw new HandlerTypeMismatch(this, message);
        }
    }
}
