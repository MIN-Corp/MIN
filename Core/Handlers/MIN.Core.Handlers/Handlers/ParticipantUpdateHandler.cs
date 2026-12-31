using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Events.Events;
using MIN.Core.Handlers.Contracts.Base;
using MIN.Core.Handlers.Contracts.Models;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Messaging.Stateless.RoomRelated.ParticipantRelated;
using MIN.Helpers.Contracts.Interfaces;

namespace MIN.Core.Handlers.Handlers;

internal sealed class ParticipantUpdateHandler : BaseHandler
{
    public ParticipantUpdateHandler(ILoggerProvider logger) : base(logger) { }

    public override IEnumerable<MessageTypeTag> HandledTypes
        => [MessageTypeTag.ParticipantUpdated];

    protected override Task<HandlerResult> HandleAsync(IMessage message, MessageContext context)
    {
        var updatedParticipant = (ParticipantUpdatedMessage)message;

        switch (context.Role)
        {
            // Стороннее обновление (не о себе и не авторское от хоста) игнорируем и не пересылаем
            case Role.Host
                when message.SenderId != updatedParticipant.NewParticipant.Id
                     && message.SenderId != context.SelfId:
                return Task.FromResult(HandlerResult.Success(stopPropagation: true));
            // Роль назначает только хост: в сообщениях от клиентов не доверяем присланному значению
            case Role.Host
                when message.SenderId != context.SelfId
                     && context.RoomContext.Participants.TryGetParticipantById(updatedParticipant.NewParticipant.Id, out var stored):
                updatedParticipant.NewParticipant.Role = stored!.Role;
                break;
        }

        if (context.RoomContext.Participants.TryGetParticipantById(updatedParticipant.NewParticipant.Id, out var existing)
            && existing?.Name == updatedParticipant.NewParticipant.Name
            && existing.Role == updatedParticipant.NewParticipant.Role)
        {
            return Task.FromResult(HandlerResult.Success());
        }

        context.RoomContext.Participants.UpdateParticipant(updatedParticipant.NewParticipant.Id, updatedParticipant.NewParticipant);
        return Task.FromResult(HandlerResult.WithEvent(new ParticipantUpdatedEvent()
        {
            RoomId = context.RoomContext.RoomId,
            NewParticipant = updatedParticipant.NewParticipant
        }));
    }
}
