using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Handlers.Contracts.Base;
using MIN.Core.Handlers.Contracts.Exceptions;
using MIN.Core.Handlers.Contracts.Models;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Enums;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Voice.Events;
using MIN.Voice.Messaging;

namespace MIN.Voice.Handlers;

internal sealed class VoiceCallStateHandler : BaseHandler
{
    /// <summary>
    /// Инициализирует новый экземпляр <see cref="VoiceCallStateHandler"/>
    /// </summary>
    public VoiceCallStateHandler(ILoggerProvider logger) : base(logger) { }

    public override IEnumerable<MessageTypeTag> HandledTypes
        => [MessageTypeTag.VoiceStateRequest, MessageTypeTag.VoiceStateResponse];

    protected override Task<HandlerResult> HandleAsync(IMessage message, MessageContext context)
    {
        switch (message)
        {
            case VoiceCallStateRequestMessage _:
                if (!context.RoomContext.Participants.TryGetParticipantById(message.SenderId, out _))
                {
                    return Task.FromResult(HandlerResult.Failure("Получил сообщение от неизвестного отправителя", stopPropagation: false, critical: true));
                }

                if (context.Role != Role.Host)
                {
                    return Task.FromResult(HandlerResult.Failure($"Получил сообщение {message.GetType()} в {nameof(VoiceCallStateHandler)} как {context.Role}, хотя не должен был", stopPropagation: false));
                }

                var allSubrooms = context.RoomContext.SubRooms.GetRoomSubRooms();
                var voiceCallSubroom = allSubrooms.FirstOrDefault(x => x.Purpose == SubRoomPurpose.Voice && x.IsActive);

                var response = new VoiceCallStateResponseMessage()
                {
                    ActiveSubRoomId = voiceCallSubroom?.Id,
                };

                if (voiceCallSubroom == null)
                {
                    return Task.FromResult(HandlerResult.WithResponse(response));
                }

            {
                response.StartedAt = voiceCallSubroom.CreatedAt;
                response.CallParticipantIds = voiceCallSubroom.Participants.Select(x => x.Id).ToList();
            }

                return Task.FromResult(HandlerResult.WithResponse(response));

            case VoiceCallStateResponseMessage voiceCallStateResponseMessage:
                LogInfo($"Получил инфу о текущем звонке: {voiceCallStateResponseMessage.ActiveSubRoomId ?? -1}");

                FinalizeStaleCalls(context,
                    voiceCallStateResponseMessage.ActiveSubRoomId,
                    voiceCallStateResponseMessage.StartedAt);

                return Task.FromResult(HandlerResult.WithEvent(new VoiceCallStateReceivedEvent()
                {
                    RoomId = context.RoomContext.RoomId,
                    StartedAt = voiceCallStateResponseMessage.StartedAt,
                    ActiveSubRoomId = voiceCallStateResponseMessage.ActiveSubRoomId,
                    CallParticipants = context.RoomContext.Participants
                        .GetParticipantByIds(voiceCallStateResponseMessage.CallParticipantIds).ToList(),
                }));

            default:
                throw new HandlerTypeMismatch(this, message);
        }
    }

    /// <summary>
    /// Завершает зависшие в истории звонки: активным может быть только один звонок,
    /// поэтому все VoiceCallStartedMessage с EndedAt == null, кроме новейшего сообщения
    /// активной подкомнаты, завершаются при синхронизации состояния
    /// </summary>
    private static void FinalizeStaleCalls(MessageContext context, int? activeSubRoomId, DateTime? activeStartedAt)
    {
        var messages = context.RoomContext.Messages;
        var now = DateTime.Now;

        var startedCalls = messages.GetHistory()
            .OfType<VoiceCallStartedMessage>()
            .OrderBy(x => x.Timestamp)
            .ToList();

        var newestPerSubRoom = startedCalls
            .GroupBy(x => x.SubRoomId)
            .ToDictionary(g => g.Key, g => g.Last());

        for (var i = 0; i < startedCalls.Count; i++)
        {
            var started = startedCalls[i];

            if (started.EndedAt != null)
            {
                continue;
            }

            var isActiveCall = activeSubRoomId != null
                               && newestPerSubRoom.TryGetValue(activeSubRoomId.Value, out var newest)
                               && newest.Id == started.Id;

            if (isActiveCall)
            {
                continue;
            }

            // Зависший звонок не мог переживать старт следующего звонка (один активный за раз),
            // а последний зависший — не мог переживать переподключение к комнате
            var bound = i + 1 < startedCalls.Count
                ? startedCalls[i + 1].Timestamp
                : activeStartedAt ?? now;

            if (bound <= started.Timestamp)
            {
                bound = now;
            }

            started.EndedAt = bound;
            messages.UpdateMessage(started.Id, started);
        }
    }
}
