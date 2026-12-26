using System.Diagnostics;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Handlers.Contracts.Base;
using MIN.Core.Handlers.Contracts.Models;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Voice.Events;
using MIN.Voice.Messaging;
using MIN.Voice.Services.Contacts.Interfaces;

namespace MIN.Voice.Handlers;

internal sealed class VoiceDataHandler : BaseHandler
{
    private readonly IVoiceCallStateService voiceCallStateService;
    private readonly IVoicePlaybackService voicePlaybackService;

    private int receivedFrames;
    private readonly Stopwatch heartbeat = Stopwatch.StartNew();

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="VoiceDataHandler"/>
    /// </summary>
    public VoiceDataHandler(IVoiceCallStateService voiceCallStateService,
        IVoicePlaybackService voicePlaybackService,
        ILoggerProvider logger) : base(logger)
    {
        this.voiceCallStateService = voiceCallStateService;
        this.voicePlaybackService = voicePlaybackService;
    }

    public override IEnumerable<MessageTypeTag> HandledTypes => [MessageTypeTag.VoiceData];

    protected override Task<HandlerResult> HandleAsync(IMessage message, MessageContext context)
    {
        var voiceData = (VoiceDataMessage)message;

        if (!voiceCallStateService.IsInVoiceCall(context.RoomContext.RoomId, voiceData.SubRoomId) && context.Role == Role.Host)
        {
            LogWarning($"[VoiceData] Дроп на хосте: не в звонке (subroom {voiceData.SubRoomId}, sender {message.SenderId})");
            return Task.FromResult(HandlerResult.Success());
        }

        if (context.SelfId == message.SenderId)
        {
            return Task.FromResult(HandlerResult.WithEvent(new VoiceDataReceivedEvent()
            {
                RoomId = context.RoomContext.RoomId,
                ParticipantId = message.SenderId
            }));
        }

        Interlocked.Increment(ref receivedFrames);
        if (heartbeat.ElapsedMilliseconds > 5_000)
        {
            LogInfo($"[VoiceData] Получено кадров за 5с: {Interlocked.Exchange(ref receivedFrames, 0)}");
            heartbeat.Restart();
        }
        voicePlaybackService.PlaySamples(message.SenderId, voiceData.SequenceNumber, voiceData.Data);

        return Task.FromResult(HandlerResult.WithEvent(new VoiceDataReceivedEvent()
        {
            RoomId = context.RoomContext.RoomId,
            ParticipantId = message.SenderId
        }));
    }
}
