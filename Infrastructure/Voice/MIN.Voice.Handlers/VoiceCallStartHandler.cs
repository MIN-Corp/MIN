using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Extensions;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Handlers.Contracts.Base;
using MIN.Core.Handlers.Contracts.Models;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Interfaces.Messaging;
using MIN.Core.Stores.Contracts.Enums;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Voice.Events;
using MIN.Voice.Messaging;

namespace MIN.Voice.Handlers;

internal sealed class VoiceCallStartHandler : BaseHandler
{
    private readonly IMessageSender messageSender;
    private readonly IMessageRouter messageRouter;
    private readonly IRoomStore roomStore;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="VoiceCallStartHandler"/>
    /// </summary>
    public VoiceCallStartHandler(IMessageSender messageSender,
        IMessageRouter messageRouter,
        IRoomStore roomStore,
        ILoggerProvider logger) : base(logger)
    {
        this.messageSender = messageSender;
        this.messageRouter = messageRouter;
        this.roomStore = roomStore;
    }

    public override IEnumerable<MessageTypeTag> HandledTypes => [MessageTypeTag.VoiceCallStartRequest];

    protected override async Task<HandlerResult> HandleAsync(IMessage message, MessageContext context)
    {
        if (context.Role != Role.Host)
        {
            return HandlerResult.Failure($"Получил сообщение {message.GetType()} в {nameof(VoiceCallStartHandler)} как {context.Role}, хотя не должен был", stopPropagation: false);
        }

        if (!context.RoomContext.Participants.TryGetParticipantById(message.SenderId, out var sender))
        {
            return HandlerResult.Failure("Получил сообщение от неизвестного отправителя", stopPropagation: false, critical: true);
        }

        var limits = (roomStore.TryGetRoom(context.RoomContext.RoomId, out var room) ? room.Limits : null) ?? new RoomLimits();

        if (!limits.CallsAllowed)
        {
            return HandlerResult.WithErrorHandled("Хост запретил звонки в этой комнате");
        }

        var senderParticipantInfo = sender!.ToParticipantInfo();
        var subRoomInfo = context.RoomContext.SubRooms.HostSubRoom(senderParticipantInfo, SubRoomPurpose.Voice);
        var subRoomId = subRoomInfo.Id;

        var voiceCallStartedMessage = new VoiceCallStartedMessage()
        {
            SubRoomId = subRoomId,
            Sender = senderParticipantInfo,
            SenderId = message.SenderId,
        };

        await messageRouter.RouteAsync(voiceCallStartedMessage, context.RoomContext.RoomId, message.SenderId, context.CancellationToken);

        if (context.SelfId == message.SenderId)
        {
            return HandlerResult.WithEvent(new VoiceCallEstablishedEvent()
            {
                RoomId = context.RoomContext.RoomId,
                SubRoomId = subRoomId,
            });
        }
        else
        {
            // sending him ready as he didnt received by sender filtering
            await messageSender.SendAsync(voiceCallStartedMessage, context.RoomContext.RoomId, context.ConnectionId, context.CancellationToken);

            return HandlerResult.WithResponse(new VoiceCallEstablishedMessage()
            {
                NeedToAnnounce = false,
                SubRoomId = subRoomId,
            });
        }
    }
}
