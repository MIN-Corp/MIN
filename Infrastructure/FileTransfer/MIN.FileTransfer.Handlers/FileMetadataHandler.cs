using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Handlers.Contracts.Base;
using MIN.Core.Handlers.Contracts.Models;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Messaging.Stateless.RoomRelated.Messages;
using MIN.Core.Services.Contracts.Interfaces.Messaging;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.FileTransfer.Events;
using MIN.FileTransfer.Messaging;
using MIN.FileTransfer.Services.Contracts.Interfaces;
using MIN.FileTransfer.Services.Contracts.Models;
using MIN.FileTransfer.Services.Contracts.Models.Enums;
using MIN.Helpers.Contracts.Interfaces;

namespace MIN.FileTransfer.Handlers;

internal sealed class FileMetadataHandler : BaseHandler
{
    private readonly IFileTransferService fileTransferService;
    private readonly IFileQuotaService fileQuotaService;
    private readonly IFileStorageService fileStorageService;
    private readonly IRoomStore roomStore;
    private readonly IMessageSender messageSender;
    private readonly IEventBus eventBus;
    private readonly IMessageRouter messageRouter;

    public FileMetadataHandler(IFileTransferService fileTransferService,
        IFileQuotaService fileQuotaService,
        IFileStorageService fileStorageService,
        IRoomStore roomStore,
        IMessageSender messageSender,
        IEventBus eventBus,
        IMessageRouter messageRouter,
        ILoggerProvider logger) : base(logger)
    {
        this.fileTransferService = fileTransferService;
        this.fileQuotaService = fileQuotaService;
        this.fileStorageService = fileStorageService;
        this.roomStore = roomStore;
        this.messageSender = messageSender;
        this.eventBus = eventBus;
        this.messageRouter = messageRouter;
    }

    public override IEnumerable<MessageTypeTag> HandledTypes => [MessageTypeTag.FileMetadata];

    protected override async Task<HandlerResult> HandleAsync(IMessage message, MessageContext context)
    {
        var metadata = (FileMetadataMessage)message;

        if (!context.RoomContext.Participants.TryGetParticipantById(metadata.SenderId, out _))
        {
            LogWarning($"Получил метаданные файла от неизвестного отправителя {metadata.SenderId}");
            return HandlerResult.Failure("Получил метаданные файла от неизвестного отправителя", stopPropagation: false);
        }

        LogInfo($"Получены метаданные файла: {metadata.FileName} ({metadata.FileSize} байт) от {metadata.SenderId}");

        if (!metadata.AsDownloaded && context.Role == Role.Client)
        {
            context.RoomContext.Messages.AddMessage(new FileMetadataMessage(metadata));
        }

        var roomId = context.RoomContext.RoomId;

        if (context.Role == Role.Host && !metadata.AsDownloaded)
        {
            var limits = (roomStore.TryGetRoom(roomId, out var room) ? room.Limits : null) ?? new RoomLimits();

            if (limits.MaxActiveTransfers > 0
                && fileTransferService.GetActiveTransfers().Count(x => x.RoomId == roomId) >= limits.MaxActiveTransfers)
            {
                LogWarning($"Отклонил метаданные файла {metadata.FileName}: лимит одновременных передач");
                await PublishTransferFailed(metadata, roomId, $"В комнате достигнут лимит одновременных передач файлов ({limits.MaxActiveTransfers})", context.CancellationToken);
                await SendOptimisticMessageDeletion(context, metadata);
                return HandlerResult.WithErrorHandled($"В комнате достигнут лимит одновременных передач файлов ({limits.MaxActiveTransfers})");
            }

            if (!fileQuotaService.TryReserveFileSlot(roomId, metadata.FileSize, metadata.Id, limits, out var quotaError))
            {
                LogWarning($"Отклонил метаданные файла {metadata.FileName}: {quotaError}");
                await PublishTransferFailed(metadata, roomId, quotaError!, context.CancellationToken);
                await SendOptimisticMessageDeletion(context, metadata);
                return HandlerResult.WithErrorHandled(quotaError!);
            }
        }

        var isHosting = context.Role == Role.Host;
        var isSelf = message.SenderId == context.SelfId;

        if (isHosting && isSelf && !metadata.AsDownloaded && !fileTransferService.TryGetFileMetadata(message.Id, out _))
        {
            try
            {
                await using var sourceStream = File.OpenRead(metadata.FilePath!);
                var storedFileName = await fileStorageService.SaveFileAsync(roomId, sourceStream, metadata.FileName, context.CancellationToken);
                var storedFilePath = fileStorageService.GetFilePath(roomId, storedFileName) ?? string.Empty;

                metadata.AsDownloaded = true;
                metadata.FilePath = storedFilePath;
                metadata.FileName = storedFileName;

                fileTransferService.RegisterFileMetadata(message.Id, roomId, storedFileName);

                await eventBus.PublishAsync(new FileTransferStartedEvent
                {
                    RoomId = roomId,
                    FileMetadataId = message.Id,
                    FileName = storedFileName,
                    FileSize = metadata.FileSize,
                    Sender = metadata.Sender,
                    Direction = FileTransferDirection.Upload,
                }, context.CancellationToken);

                await eventBus.PublishAsync(new FileTransferCompletedEvent
                {
                    RoomId = roomId,
                    FileMetadataId = message.Id,
                    SenderId = metadata.SenderId,
                    FilePath = storedFilePath,
                }, context.CancellationToken);
            }
            catch (Exception ex)
            {
                LogError($"Не удалось сохранить файл {metadata.FileName} в хранилище комнаты: {ex.Message}");
                await PublishTransferFailed(metadata, roomId, "Не удалось сохранить файл в хранилище комнаты", context.CancellationToken);
                await SendOptimisticMessageDeletion(context, metadata);
                return HandlerResult.WithErrorHandled("Не удалось сохранить файл в хранилище комнаты");
            }
        }

        var copy = new FileMetadataMessage(metadata);

        var hasAccess = isSelf || message.RecipientId == context.SelfId || message.IsPublic;
        var isHostDownload = !isHosting
            || metadata.AsDownloaded
            || (isHosting && isSelf);

        if (hasAccess && isHostDownload)
        {
            await eventBus.PublishAsync(new FileMetaDataMessageReceivedEvent()
            {
                RoomId = roomId,
                Message = copy,
            });

            if (isHosting && metadata.AsDownloaded)
            {
                if (isSelf)
                {
                    context.RoomContext.Messages.AddMessage(copy);
                }

                return HandlerResult.Success();
            }
        }

        fileTransferService.RegisterFileMetadata(message.Id, roomId, metadata.FileName, !metadata.AsDownloaded
            ? copy.FilePath
            : null);

        if (!isHosting || isSelf)
        {
            return HandlerResult.Success();
        }

        LogInfo($"Хост: регистрирую загрузку файла {metadata.FileName} (TransferId: {metadata.TransferId})");

        fileTransferService.RegisterPendingMetadata(metadata.TransferId, metadata.FileName);
        var pendingSubscription = eventBus.Subscribe(async (FilePendingMetaDataReceivedEvent e, CancellationToken _) =>
        {
            if (e.TransferId != metadata.TransferId)
            {
                return;
            }

            metadata.AsDownloaded = true;
            metadata.FilePath = e.FilePath;
            metadata.FileName = Path.GetFileName(e.FilePath);
            fileTransferService.RegisterFileMetadata(message.Id, roomId, metadata.FileName);

            context.RoomContext.Messages.AddMessage(new FileMetadataMessage(metadata));
            await messageRouter.RouteAsync(metadata, roomId, metadata.SenderId, context.CancellationToken);
        });

        fileTransferService.RegisterTransfer(new TransferInfo
        {
            TransferId = metadata.TransferId,
            FileMetadataId = metadata.Id,
            RoomId = roomId,
            SenderId = metadata.SenderId,
            Direction = FileTransferDirection.Upload,
            FileName = metadata.FileName,
            FileSize = metadata.FileSize,
            SubscriptionToken = pendingSubscription,
        });

        await eventBus.PublishAsync(new FileTransferStartedEvent
        {
            RoomId = roomId,
            FileMetadataId = metadata.Id,
            FileName = metadata.FileName,
            FileSize = metadata.FileSize,
            Sender = metadata.Sender,
            Direction = FileTransferDirection.Upload,
        });

        LogInfo($"Отправляю FileTransferRequest (Upload) участнику {metadata.SenderId} для файла {metadata.FileName}");

        return HandlerResult.WithResponse(new FileTransferRequestMessage
        {
            TransferId = metadata.TransferId,
            RecipientId = metadata.SenderId,
            FileMetadataId = message.Id,
            Direction = FileTransferDirection.Upload,
        }, stopPropagation: true);
    }

    /// <summary>
    /// Сообщить отправителю файла, что передача не состоится
    /// </summary>
    private async Task PublishTransferFailed(FileMetadataMessage metadata, Guid roomId, string errorMessage, CancellationToken cancellationToken)
    {
        await eventBus.PublishAsync(new FileTransferFailedEvent
        {
            RoomId = roomId,
            SenderId = metadata.SenderId,
            FileMetadataId = metadata.Id,
            TransferId = metadata.TransferId,
            ErrorMessage = errorMessage,
        }, cancellationToken);
    }

    private async Task SendOptimisticMessageDeletion(MessageContext context, FileMetadataMessage metadata)
    {
        if (metadata.SenderId != context.SelfId
            && context.RoomContext.Connections.TryGetConnectionIdFromParticipantId(metadata.SenderId, out var senderConnectionId))
        {
            await messageSender.SendAsync(new MessageDeleteMessage
            {
                MessageIdToDelete = metadata.Id,
                SenderId = context.SelfId,
            }, context.RoomContext.RoomId, senderConnectionId, context.CancellationToken);
        }
    }
}
