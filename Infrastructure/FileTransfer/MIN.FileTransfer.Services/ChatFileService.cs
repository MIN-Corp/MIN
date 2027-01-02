using MIN.Common.Core.Contracts.Interfaces;
using MIN.Core.Entities.Contracts.Extensions;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Interfaces.Messaging;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Registries.Interfaces;
using MIN.FileTransfer.Events;
using MIN.FileTransfer.Messaging;
using MIN.FileTransfer.Messaging.Enums;
using MIN.FileTransfer.Services.Contracts.Interfaces;
using MIN.FileTransfer.Services.Contracts.Models;

namespace MIN.FileTransfer.Services;

/// <inheritdoc cref="IChatFileService"/>
public sealed class ChatFileService : IChatFileService
{
    private readonly IFileHelperService fileHelperService;
    private readonly IFileTransferService fileTransferService;
    private readonly IFileStorageService fileStorageService;
    private readonly IMessageRouter messageRouter;
    private readonly IRoomFactory roomFactory;
    private readonly IRoomConnectionRegistry registry;
    private readonly IEventBus eventBus;
    private readonly IRoomStore roomStore;
    private readonly IIdentityService identityService;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ChatFileService"/>
    /// </summary>
    public ChatFileService(IFileHelperService fileHelperService,
        IFileTransferService fileTransferService,
        IFileStorageService fileStorageService,
        IMessageRouter messageRouter,
        IRoomConnectionRegistry registry,
        IRoomFactory roomFactory,
        IEventBus eventBus,
        IRoomStore roomStore,
        IIdentityService identityService)
    {
        this.fileHelperService = fileHelperService;
        this.fileTransferService = fileTransferService;
        this.fileStorageService = fileStorageService;
        this.messageRouter = messageRouter;
        this.registry = registry;
        this.roomFactory = roomFactory;
        this.eventBus = eventBus;
        this.roomStore = roomStore;
        this.identityService = identityService;
    }

    async Task IChatFileService.SendFileAsync(Guid roomId, string content, string fileName, string filePath, Guid? recipientId, Guid? replyToId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !Path.Exists(filePath))
        {
            throw new ArgumentException("Файл не найден", nameof(filePath));
        }

        var transferId = Guid.NewGuid();

        var replyToMessage = roomFactory.GetOrCreateContext(roomId).Messages.GetMessageById(replyToId ?? Guid.Empty);
        var replyToDescription = (replyToMessage as IDescribable)?.GetDescription();

        var fileSize = fileHelperService.GetFileSize(filePath);


        if (roomStore.TryGetRoom(roomId, out var room)
            && room.Limits is { MaxFileSizeBytes: > 0 } limits
            && fileSize > limits.MaxFileSizeBytes)
        {
            throw new InvalidOperationException(
                $"Файл превышает максимальный размер {limits.MaxFileSizeBytes / (1024 * 1024)} МБ");
        }

        var message = new FileMetadataMessage
        {
            TransferId = transferId,
            Content = content,
            Sender = identityService.SelfParticipant.ToParticipantInfo(),
            FileName = fileName,
            SenderId = identityService.SelfParticipant.Id,
            FilePath = filePath,
            FileSize = fileSize,
            RecipientId = recipientId,
            ReplyToMessageId = replyToId,
            ReplyToMessageDescription = replyToDescription,
        };

        if (!registry.IsHosting(roomId))
        {
            // Ожидаем, что хост запросит с нас файл
            var info = new TransferInfo
            {
                TransferId = transferId,
                FileMetadataId = message.Id,
                RoomId = roomId,
                SenderId = identityService.SelfParticipant.Id,
                Direction = FileTransferDirection.Upload,
                FileName = fileName,
                FileSize = fileSize
            };
            fileTransferService.RegisterTransfer(info);
        }

        await messageRouter.RouteAsync(message, roomId, identityService.SelfParticipant.Id, cancellationToken);
    }

    async Task IChatFileService.RequestFileDownloadAsync(Guid roomId, FileMetadataMessage fileMetadataMessage, CancellationToken cancellationToken)
    {
        if (fileStorageService.FileExists(roomId, fileMetadataMessage.FileName)
            || Path.Exists(fileMetadataMessage.FilePath))
        {
            var savedFilePath = fileMetadataMessage.FilePath;
            fileMetadataMessage.FilePath = fileStorageService
                    .GetFilePath(roomId, fileMetadataMessage.FileName) ?? savedFilePath;

            await eventBus.PublishAsync(new FileTransferCompletedEvent()
            {
                FileMetadataId = fileMetadataMessage.Id,
                RoomId = roomId,
                FilePath = fileMetadataMessage.FilePath!,
                SenderId = identityService.SelfParticipant.Id,
            }, cancellationToken);
            return;
        }

        var transferId = Guid.NewGuid();
        fileMetadataMessage.TransferId = transferId;

        var info = new TransferInfo
        {
            TransferId = transferId,
            FileMetadataId = fileMetadataMessage.Id,
            RoomId = roomId,
            SenderId = identityService.SelfParticipant.Id,
            Direction = FileTransferDirection.Download,
            FileName = fileMetadataMessage.FileName,
            FileSize = fileMetadataMessage.FileSize
        };

        fileTransferService.RegisterTransfer(info);

        await eventBus.PublishAsync(new FileTransferStartedEvent
        {
            RoomId = roomId,
            FileMetadataId = fileMetadataMessage.Id,
            FileName = fileMetadataMessage.FileName,
            FileSize = fileMetadataMessage.FileSize,
            Sender = fileMetadataMessage.Sender,
            Direction = FileTransferDirection.Download,
        }, cancellationToken);

        var message = new FileTransferRequestMessage
        {
            TransferId = transferId,
            FileName = fileMetadataMessage.FileName,
            FileMetadataId = fileMetadataMessage.Id,
            Direction = FileTransferDirection.Download,
        };

        await messageRouter.RouteAsync(message, roomId, identityService.SelfParticipant.Id, cancellationToken);
    }

    async Task IChatFileService.CancelFileDownloadAsync(Guid roomId, FileMetadataMessage fileMessage, CancellationToken cancellationToken)
    {
        var message = new FileTransferCancelMessage
        {
            TransferId = fileMessage.TransferId,
            FileMetadataId = fileMessage.Id,
        };

        await messageRouter.RouteAsync(message, roomId, identityService.SelfParticipant.Id, cancellationToken);
    }
}
