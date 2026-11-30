using MIN.Common.Core.Contracts.Interfaces;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Events.Events;
using MIN.Core.Handlers.Contracts.Base;
using MIN.Core.Handlers.Contracts.Models;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Messaging.Stateless.RoomRelated.Messages;
using MIN.Core.Services.Contracts.Interfaces.Moderation;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Helpers.Contracts.Interfaces;

namespace MIN.Core.Handlers.Handlers;

internal sealed class MessageUpdateHandler : BaseHandler
{
    private readonly ISlowModeService slowModeService;
    private readonly IRoomStore roomStore;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="MessageUpdateHandler"/>
    /// </summary>
    public MessageUpdateHandler(ISlowModeService slowModeService,
        IRoomStore roomStore,
        ILoggerProvider logger) : base(logger)
    {
        this.slowModeService = slowModeService;
        this.roomStore = roomStore;
    }

    public override IEnumerable<MessageTypeTag> HandledTypes => [MessageTypeTag.MessageUpdate];

    protected override Task<HandlerResult> HandleAsync(IMessage message, MessageContext context)
    {
        var messageUpdate = (MessageUpdateMessage)message;
        var roomId = context.RoomContext.RoomId;

        if (context.Role == Role.Host)
        {
            var limits = roomStore.TryGetRoom(roomId, out var room)
                ? room.Limits ?? new RoomLimits()
                : new RoomLimits();

            if (limits.SlowModeSeconds > 0
                && !slowModeService.TryAcquire(roomId, message.SenderId, TimeSpan.FromSeconds(limits.SlowModeSeconds), out var remaining))
            {
                return Task.FromResult(HandlerResult.WithErrorHandled($"Слишком часто: в комнате включён медленный режим, подождите {Math.Ceiling(remaining.TotalSeconds)} сек."));
            }

            if (limits.MaxMessageLength > 0
                && messageUpdate.NewMessage is IContentEditable editable
                && editable.Content.Length > limits.MaxMessageLength)
            {
                return Task.FromResult(HandlerResult.WithErrorHandled($"Сообщение превышает максимальную длину {limits.MaxMessageLength} символов"));
            }
        }

        var existingMessage = context.RoomContext.Messages.GetMessageById(messageUpdate.MessageIdToEdit);
        if (existingMessage == null)
        {
            LogWarning("Поступило сообщение на редактирование, но его не нашлось в памяти");

            return Task.FromResult(context.Role == Role.Host
                ? HandlerResult.WithErrorHandled("Сообщение, которое вы хотели отредактировать, не найдено")
                : HandlerResult.Success());
        }

        if (context.Role == Role.Host)
        {
            if (existingMessage.SenderId != message.SenderId)
            {
                return Task.FromResult(HandlerResult.WithErrorHandled("Сообщение, которое вы хотели отредактировать, было отправлено не вами"));
            }

            if (existingMessage is not IUpdatableMessage)
            {
                return Task.FromResult(HandlerResult.WithErrorHandled("Сообщение, которое вы хотели отредактировать, не может быть отредактировано"));
            }
        }

        if (existingMessage is not IUpdatableMessage updateable)
        {
            return Task.FromResult(HandlerResult.Success());
        }

        if (existingMessage is IReplyable updatableReplyable && messageUpdate.NewMessage is IReplyable updatedReplyable)
        {
            updatableReplyable.ReplyToMessageDescription = updatedReplyable.ReplyToMessageDescription;
            updatableReplyable.ReplyToMessageId = updatedReplyable.ReplyToMessageId;
        }
        updateable.Update(messageUpdate.NewMessage);

        context.RoomContext.Messages.UpdateMessage(messageUpdate.MessageIdToEdit, existingMessage);

        var replyables = context.RoomContext.Messages.GetHistory().Where(x => x is IReplyable);
        foreach (var replyableMessage in replyables)
        {
            var replyable = (IReplyable)replyableMessage;

            if (replyable.ReplyToMessageId != messageUpdate.MessageIdToEdit)
            {
                continue;
            }

            replyable.ReplyToMessageDescription = (updateable as IDescribable)?.GetDescription();
            context.RoomContext.Messages.UpdateMessage(replyableMessage.Id, replyableMessage);
        }

        return Task.FromResult(HandlerResult.WithEvent(new MessageUpdatedEvent()
        {
            MessageId = messageUpdate.MessageIdToEdit,
            NewMessage = messageUpdate.NewMessage,
            RoomId = context.RoomContext.RoomId
        }));

    }
}
