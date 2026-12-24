using MIN.Core.Handlers.Contracts.Base;
using MIN.Core.Handlers.Contracts.Models;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Helpers.Contracts.Interfaces;
using MIN.ScreenDemo.Messaging;
using MIN.ScreenDemo.Services.Contracts.Interfaces;

namespace MIN.ScreenDemo.Handlers;

internal sealed class ScreenDemoKeyframeRequestHandler : BaseHandler
{
    private readonly IScreenDemoTransmitter screenDemoTransmitter;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ScreenDemoKeyframeRequestHandler"/>
    /// </summary>
    public ScreenDemoKeyframeRequestHandler(IScreenDemoTransmitter screenDemoTransmitter,
        ILoggerProvider logger) : base(logger)
    {
        this.screenDemoTransmitter = screenDemoTransmitter;
    }

    public override IEnumerable<MessageTypeTag> HandledTypes => [MessageTypeTag.ScreenDemoKeyframeRequest];

    protected override Task<HandlerResult> HandleAsync(IMessage message, MessageContext context)
    {
        var request = (ScreenDemoKeyframeRequestMessage)message;

        if (context.SelfId != request.RecipientId)
        {
            return Task.FromResult(HandlerResult.Success());
        }

        screenDemoTransmitter.RequestKeyframe(request.SubRoomId);

        return Task.FromResult(HandlerResult.Success());
    }
}
