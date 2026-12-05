using MIN.Chat.Events;
using MIN.Chat.Messaging;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Extensions;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Handlers.Contracts.Base;
using MIN.Core.Handlers.Contracts.Models;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Interfaces.Moderation;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Helpers.Contracts.Interfaces;

namespace MIN.Chat.Handlers;

internal sealed class ChatTextHandler : BaseHandler
{
    private readonly ISlowModeService slowModeService;
    private readonly IHistoryTrimService historyTrimService;
    private readonly IRoomStore roomStore;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ChatTextHandler"/>
    /// </summary>
    public ChatTextHandler(ISlowModeService slowModeService,
        IHistoryTrimService historyTrimService,
        IRoomStore roomStore,
        ILoggerProvider logger) : base(logger)
    {
        this.slowModeService = slowModeService;
        this.historyTrimService = historyTrimService;
        this.roomStore = roomStore;
    }

    public override IEnumerable<MessageTypeTag> HandledTypes => [MessageTypeTag.ChatTextMessage];

    protected override async Task<HandlerResult> HandleAsync(IMessage message, MessageContext context)
    {
        var chatTextMessage = (ChatTextMessage)message;
        var roomId = context.RoomContext.RoomId;

        if (!context.RoomContext.Participants.TryGetParticipantById(message.SenderId, out var sender))
        {
            return HandlerResult.Failure("Получил сообщение от неизвестного отправителя", stopPropagation: false, critical: true);
        }

        if (context.Role == Role.Host)
        {
            var limits = roomStore.TryGetRoom(roomId, out var room)
                ? room.Limits ?? new RoomLimits()
                : new RoomLimits();

            if (limits.MaxMessageLength > 0 && chatTextMessage.Content.Length > limits.MaxMessageLength)
            {
                return HandlerResult.WithErrorHandled($"Сообщение превышает максимальную длину {limits.MaxMessageLength} символов");
            }

            if (limits.SlowModeSeconds > 0
                && !slowModeService.TryAcquire(roomId, message.SenderId, TimeSpan.FromSeconds(limits.SlowModeSeconds), out var remaining))
            {
                return HandlerResult.WithErrorHandled($"Слишком часто: в комнате включён медленный режим, подождите {Math.Ceiling(remaining.TotalSeconds)} сек.");
            }
        }

        context.RoomContext.Messages.AddMessage(chatTextMessage);

        if (context.Role == Role.Host)
        {
            await historyTrimService.TrimIfNeededAsync(roomId, chatTextMessage.Id, context.CancellationToken);
        }

        if (message.SenderId == context.SelfId || message.RecipientId == context.SelfId || message.IsPublic)
        {
            return HandlerResult.WithEvent(new ChatTextMessageReceivedEvent()
            {
                Message = chatTextMessage,
                RoomId = roomId,
                Sender = sender!.ToParticipantInfo()
            });
        }

        return HandlerResult.Success();
    }
}
