using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Events;
using MIN.Core.Handlers.Contracts.Base;
using MIN.Core.Handlers.Contracts.Exceptions;
using MIN.Core.Handlers.Contracts.Models;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Messaging.Stateless.RoomRelated.RoomInfo;
using MIN.Core.Messaging.Stateless.RoomRelated.Sync;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Transport.Contracts.Interfaces;
using MIN.Helpers.Contracts.Interfaces;

namespace MIN.Core.Handlers.Handlers;

internal sealed class RoomInfoHandler : BaseHandler
{
    private readonly IRoomStore roomStore;
    private readonly IEventBus eventBus;

    public RoomInfoHandler(IRoomStore roomStore,
        IEventBus eventBus,
        ILoggerProvider logger) : base(logger)
    {
        this.roomStore = roomStore;
        this.eventBus = eventBus;
    }

    public override IEnumerable<MessageTypeTag> HandledTypes
        => [MessageTypeTag.RoomInfoRequest, MessageTypeTag.RoomInfoResponse, MessageTypeTag.RoomInfoUpdated];

    protected override async Task<HandlerResult> HandleAsync(IMessage message, MessageContext context)
    {
        var roomId = context.RoomContext.RoomId;

        switch (message)
        {
            case RoomInfoRequestMessage roomInfoRequestMessage:
                LogInfo($"Отправляю информацию о комнате с id {roomId}");
                return HandlerResult.WithResponse(new RoomInfoResponseMessage
                {
                    Room = roomStore.GetRoomFor(message.SenderId, roomId, roomInfoRequestMessage.IsRejoin),
                });

            case RoomInfoResponseMessage roomInfoResponse:

                var lastMessage = context.RoomContext.Messages.GetLastMessage();

                if (lastMessage != null)
                {
                    var room = roomStore.GetRoom(roomId);
                    room.Name = roomInfoResponse.Room.Name;
                    room.MaximumParticipants = roomInfoResponse.Room.MaximumParticipants;
                    room.CurrentParticipants = roomInfoResponse.Room.CurrentParticipants;
                    context.RoomContext.Participants.Bind(room.CurrentParticipants);
                    room.TotalMessageCount = roomInfoResponse.Room.TotalMessageCount;
                    room.Limits = roomInfoResponse.Room.Limits ?? room.Limits;
                    room.Rules = roomInfoResponse.Room.Rules;

                    return HandlerResult.WithResponse(new RoomSyncRequestMessage
                    {
                        LocalParticipant = context.RoomContext.Participants.GetParticipantById(context.SelfId),
                        MessagesAfterMessageId = lastMessage.Id,
                        MessagesAfterTimestamp = lastMessage.Timestamp,
                    });
                }

                // Адреса подключения — локальная настройка клиента: не перезаписываем
                // их списком хоста, сохраняем то, по чему клиент реально подключался
                var knownConnectionAddresses = roomStore.TryGetRoom(roomId, out var registeredRoom)
                    ? registeredRoom.ConnectionAddresses
                    : null;
                var savedLocalSettings = roomStore.TryGetRoom(roomId, out registeredRoom)
                    ? registeredRoom.LocalRoomSettings
                    : null;

                roomStore.Register(roomInfoResponse.Room);

                var connectionAddresses = knownConnectionAddresses as IEndpoint[] ?? knownConnectionAddresses?.ToArray();
                if (connectionAddresses?.Length > 0)
                {
                    roomStore.GetRoom(roomId).ConnectionAddresses = connectionAddresses;
                }

                if (savedLocalSettings != null)
                {
                    roomStore.GetRoom(roomId).LocalRoomSettings = savedLocalSettings;
                }

                var history = roomInfoResponse.Room.ChatHistory;
                foreach (var roomMessage in history)
                {
                    context.RoomContext.Messages.AddMessage(roomMessage);
                }

                LogInfo($"Получил информацию о комнате с id {roomInfoResponse.Room.Id} сообщений {roomInfoResponse.Room.TotalMessageCount}");

                await eventBus.PublishAsync(new RoomStateChangedEvent
                {
                    Room = roomInfoResponse.Room,
                }, context.CancellationToken);

                return HandlerResult.WithEvent(new RoomJoinedEvent
                {
                    RoomId = roomInfoResponse.Room.Id,
                    RoomInfo = new RoomInfo(roomInfoResponse.Room),
                });

            case RoomInfoUpdatedMessage roomInfoUpdated:
                var existingRoom = roomStore.GetRoom(roomId);
                existingRoom.Name = roomInfoUpdated.Room.Name;
                existingRoom.MaximumParticipants = roomInfoUpdated.Room.MaximumParticipants;
                existingRoom.Limits = roomInfoUpdated.Room.Limits ?? existingRoom.Limits;
                existingRoom.Rules = roomInfoUpdated.Room.Rules;

                return HandlerResult.WithEvent(new RoomInfoUpdatedMessageEvent()
                {
                    RoomInfo = roomInfoUpdated.Room,
                    Endpoints = roomInfoUpdated.Endpoints,
                });

            default:
                throw new HandlerTypeMismatch(this, message);
        }
    }
}
