using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Extensions;
using MIN.Core.Handlers.Contracts.Base;
using MIN.Core.Handlers.Contracts.Models;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Interfaces.Messaging;
using MIN.Core.Stores.Contracts.Enums;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Sessions.Core.Messaging.OutOfSubRoom;
using MIN.Sessions.Core.Services.Contracts.Enums;
using MIN.Sessions.Core.Services.Contracts.Interfaces;
using MIN.Sessions.Core.Transport.Contracts.Enums;
using MIN.Sessions.Core.Transport.Contracts.Models;

namespace MIN.Sessions.Core.Handlers;

internal sealed class SessionHostHandler : BaseHandler
{
    private readonly IMessageSender messageSender;
    private readonly IMessageRouter messageRouter;
    private readonly ISessionScanner sessionScanner;
    private readonly ISessionInstanceManager sessionInstanceManager;
    private readonly IRoomStore roomStore;

    public SessionHostHandler(IMessageSender messageSender,
        IMessageRouter messageRouter,
        ISessionScanner sessionScanner,
        ISessionInstanceManager sessionInstanceManager,
        IRoomStore roomStore,
        ILoggerProvider logger) : base(logger)
    {
        this.messageSender = messageSender;
        this.messageRouter = messageRouter;
        this.sessionScanner = sessionScanner;
        this.sessionInstanceManager = sessionInstanceManager;
        this.roomStore = roomStore;
    }

    public override IEnumerable<MessageTypeTag> HandledTypes => [MessageTypeTag.SessionHostRequest];

    protected override async Task<HandlerResult> HandleAsync(IMessage message, MessageContext context)
    {
        var sessionHostRequestMessage = (SessionHostRequestMessage)message;

        if (context.Role != Role.Host)
        {
            return HandlerResult.Failure($"Получил сообщение {message.GetType()} в" +
                $"{nameof(SessionHostHandler)} как {context.Role}, хотя не должен был",
                stopPropagation: false);
        }

        if (!context.RoomContext.Participants.TryGetParticipantById(message.SenderId, out var sender))
        {
            return HandlerResult.Failure("Получил сообщение от неизвестного отправителя", stopPropagation: false, critical: true);
        }

        var senderParticipantInfo = sender!.ToParticipantInfo();
        var roomId = context.RoomContext.RoomId;

        var maxSessions = (roomStore.TryGetRoom(roomId, out var room) ? room.Limits : null)?.MaxActiveSessions ?? 0;

        if (maxSessions > 0
            && sessionInstanceManager.GetServerInstancesCount(roomId) >= maxSessions)
        {
            return HandlerResult.WithErrorHandled($"В комнате достигнут лимит активных сессий ({maxSessions})");
        }

        var session = sessionScanner.GetSessionById(sessionHostRequestMessage.SessionId);

        if (session == null)
        {
            return HandlerResult.WithErrorHandled("У хоста не установлена программа сервера этой сессии");
        }

        if (session.Version != sessionHostRequestMessage.SessionVersion)
        {
            var clientOnOlderVersion = session.Version > sessionHostRequestMessage.SessionVersion ? "Вы" : "Хост";
            return HandlerResult.WithErrorHandled($"{clientOnOlderVersion} на устаревшей версии сессии: " +
                $"\nВаша версия сессии - {sessionHostRequestMessage.SessionVersion}" +
                $"\nВерсия сессии хоста комнаты - {session.Version}");
        }

        if (session.Kind == SessionKind.PortTunnel && message.SenderId != context.SelfId)
        {
            return HandlerResult.WithErrorHandled("Туннельные сессии может запустить только хост комнаты");
        }

        if (sessionHostRequestMessage.SubRoomId != null
            && !context.RoomContext.SubRooms.ActivateSubRoom(sessionHostRequestMessage.SubRoomId.Value, senderParticipantInfo))
        {
            return HandlerResult.WithErrorHandled("Хост не смог создать подкомнату");
        }

        var subRoomId = sessionHostRequestMessage.SubRoomId;
        var isHosted = false;

        if (subRoomId == null)
        {
            var subRoomInfo = context.RoomContext.SubRooms.HostSubRoom(senderParticipantInfo,
                SubRoomPurpose.Activity, session.MaximumParticipants, includeCreator: session.Kind != SessionKind.PortTunnel);
            isHosted = true;
            subRoomId = subRoomInfo.Id;
        }

        var instanceContext = new SessionInstanceContext(roomId, subRoomId.Value, SessionInstanceRole.Server);

        var instance = await sessionInstanceManager.StartAsync(session,
            instanceContext, context.CancellationToken).ConfigureAwait(false);

        if (instance == null)
        {
            context.RoomContext.SubRooms.TryStopSubRoom(subRoomId.Value, message.SenderId);
            return HandlerResult.WithErrorHandled(session.Kind == SessionKind.PortTunnel
                ? "Не удалось запустить туннель сессии"
                : "У хоста повреждёна или утеряна программа сервера");
        }

        if (isHosted)
        {
            var hostReadyMessage = new SessionReadyMessage()
            {
                SubRoomId = subRoomId.Value,
                CurrentParticipantAmount = session.Kind == SessionKind.PortTunnel ? 0 : 1,
                Session = session,
                Sender = senderParticipantInfo,
                SenderId = message.SenderId,
                ThumbnailData = sessionScanner.LoadThumbnail(session.SessionId)
            };

            if (session.Kind != SessionKind.PortTunnel)
            {
                instance.NotifyParticipantJoined(senderParticipantInfo);
            }

            await messageRouter.RouteAsync(hostReadyMessage, roomId, message.SenderId, context.CancellationToken).ConfigureAwait(false);

            if (context.SelfId == message.SenderId)
            {
                if (session.Kind != SessionKind.PortTunnel)
                {
                    await messageRouter.RouteAsync(new SessionJoinResponseMessage()
                    {
                        NeedToAnnounce = false,
                        SessionId = session.SessionId,
                        SubRoomId = subRoomId.Value,
                    }, context.RoomContext.RoomId, context.SelfId, context.CancellationToken).ConfigureAwait(false);
                }

                return HandlerResult.Success();
            }
            else
            {
                // sending him ready as he didn't receive by sender filtering
                await messageSender.SendAsync(hostReadyMessage, roomId, context.ConnectionId, context.CancellationToken).ConfigureAwait(false);

                return HandlerResult.WithResponse(new SessionJoinResponseMessage()
                {
                    NeedToAnnounce = false,
                    SessionId = session.SessionId,
                    SubRoomId = subRoomId.Value,
                });
            }
        }

        if (context.SelfId == message.SenderId)
        {
            if (session.Kind != SessionKind.PortTunnel)
            {
                await messageRouter.RouteAsync(new SessionJoinResponseMessage()
                {
                    NeedToAnnounce = true,
                    SessionId = session.SessionId,
                    SubRoomId = subRoomId.Value,
                }, roomId, context.SelfId, context.CancellationToken).ConfigureAwait(false);
            }
        }
        else
        {
            await messageSender.SendAsync(new SessionJoinResponseMessage()
            {
                NeedToAnnounce = true,
                SessionId = session.SessionId,
                SubRoomId = subRoomId.Value,
            }, roomId, context.RoomContext.Connections.GetConnectionIdFromParticipantId(message.SenderId),
                context.CancellationToken).ConfigureAwait(false);
        }

        return HandlerResult.Success();
    }
}
