using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Stateless.RoomRelated.Messages;
using MIN.Core.Services.Contracts.Interfaces.Messaging;
using MIN.Core.Services.Contracts.Interfaces.Moderation;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Registries.Interfaces;
using MIN.Helpers.Contracts.Interfaces;

namespace MIN.Core.Services.Moderation;

/// <inheritdoc cref="IHistoryTrimService"/>
public sealed class HistoryTrimService : IHistoryTrimService
{
    /// <summary>
    /// Типы сообщений, подлежащие авто удалению
    /// </summary>
    /// <remarks>
    /// Расширяется по мере появления лимитов в других модулях (файлы, сессии)
    /// </remarks>
    private readonly static List<MessageTypeTag> trimmableTypes =
        [MessageTypeTag.ChatTextMessage, MessageTypeTag.FileMetadata];

    private readonly IRoomStore roomStore;
    private readonly IRoomFactory roomFactory;
    private readonly IRoomConnectionRegistry registry;
    private readonly IMessageRouter messageRouter;
    private readonly IIdentityService identityService;
    private readonly ILoggerProvider logger;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="HistoryTrimService"/>
    /// </summary>
    public HistoryTrimService(IRoomStore roomStore,
        IRoomFactory roomFactory,
        IRoomConnectionRegistry registry,
        IMessageRouter messageRouter,
        IIdentityService identityService,
        ILoggerProvider logger)
    {
        this.roomStore = roomStore;
        this.roomFactory = roomFactory;
        this.registry = registry;
        this.messageRouter = messageRouter;
        this.identityService = identityService;
        this.logger = logger;
    }

    async Task IHistoryTrimService.TrimIfNeededAsync(Guid roomId, Guid? protectedMessageId, CancellationToken cancellationToken)
    {
        if (!registry.IsHosting(roomId) || !roomStore.TryGetRoom(roomId, out var room))
        {
            return;
        }

        var maxMessages = room.Limits?.MaxHistoryMessages ?? 0;
        if (maxMessages <= 0)
        {
            return;
        }

        var context = roomFactory.GetRoomContext(roomId);
        if (context == null)
        {
            return;
        }

        var excessCount = context.Messages.GetMessageCount() - maxMessages;
        if (excessCount <= 0)
        {
            return;
        }

        // Хранилище хранит сообщения в хронологическом порядке: первые — самые старые
        var oldestTrimmable = context.Messages.GetHistory()
            .Where(m => trimmableTypes.Contains(m.TypeTag) && m.Id != protectedMessageId)
            .Take(excessCount)
            .ToList();

        if (oldestTrimmable.Count == 0)
        {
            return;
        }

        logger.Log($"Лимит истории превышен: удаляю {oldestTrimmable.Count} старых сообщений в комнате {roomId}");

        var selfId = identityService.SelfParticipant.Id;
        foreach (var message in oldestTrimmable)
        {
            await messageRouter.RouteAsync(new MessageDeleteMessage
            {
                MessageIdToDelete = message.Id,
            }, roomId, selfId, cancellationToken);
        }

        room.TotalMessageCount = context.Messages.GetMessageCount();
    }
}
