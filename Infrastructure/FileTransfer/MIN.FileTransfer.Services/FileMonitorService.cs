using MIN.Common.Core.Contracts.Interfaces;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Events;
using MIN.Core.Services.Contracts.Interfaces.Moderation;
using MIN.Core.Stores.Contracts.Registries.Interfaces;
using MIN.FileTransfer.Events;
using MIN.FileTransfer.Services.Contracts.Interfaces;
using MIN.FileTransfer.Services.Contracts.Models.Enums;
using MIN.Helpers.Contracts.Interfaces;

namespace MIN.FileTransfer.Services;

/// <summary>
/// Сервис по отслеживанию состояния возможности передачи файла
/// </summary>
public sealed class FileMonitorService : IHostedService
{
    private readonly IEventBus eventBus;
    private readonly IRoomConnectionRegistry registry;
    private readonly INetworkErrorHandler errorHandler;
    private readonly IFileTransferService fileTransferService;
    private readonly IFileStorageService fileStorageService;
    private readonly IFileQuotaService fileQuotaService;
    private readonly ILoggerProvider logger;

    int IHostedService.Priority => 0;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="FileMonitorService"/>
    /// </summary>
    public FileMonitorService(IEventBus eventBus,
        IRoomConnectionRegistry registry,
        INetworkErrorHandler errorHandler,
        IFileTransferService fileTransferService,
        IFileStorageService fileStorageService,
        IFileQuotaService fileQuotaService,
        ILoggerProvider logger)
    {
        this.eventBus = eventBus;
        this.registry = registry;
        this.errorHandler = errorHandler;
        this.fileTransferService = fileTransferService;
        this.fileStorageService = fileStorageService;
        this.fileQuotaService = fileQuotaService;
        this.logger = logger;
    }

    Task IHostedService.StartAsync(CancellationToken cancellationToken)
    {
        eventBus.Subscribe<ParticipantLeftEvent>(OnParticipantLeft);
        eventBus.Subscribe<RoomWentOfflineEvent>(WentOffline);
        eventBus.Subscribe<MessageDeletedEvent>(OnMessageDeleted);
        eventBus.Subscribe<FileTransferFailedEvent>(OnFileTransferFailed);

        return Task.CompletedTask;
    }

    private Task OnFileTransferFailed(FileTransferFailedEvent eventMessage, CancellationToken cancellationToken)
    {
        if (eventMessage.TransferId.HasValue)
        {
            fileTransferService.RemoveTransfer(eventMessage.TransferId.Value);
        }

        return Task.CompletedTask;
    }

    private async Task OnParticipantLeft(ParticipantLeftEvent eventMessage, CancellationToken cancellationToken)
    {
        var activeTransfers = fileTransferService.GetActiveTransfers();
        foreach (var transfer in activeTransfers.Where(x => x.SenderId == eventMessage.Message.Participant.Id))
        {
            var excuse = (eventMessage.Message as IDescribable).GetDescription();

            logger.Log($"Ошибка при передаче файла из потока {transfer.TransferId}: {excuse}");

            await eventBus.PublishAsync(new FileTransferFailedEvent
            {
                RoomId = eventMessage.RoomId,
                SenderId = transfer.SenderId,
                FileMetadataId = transfer.FileMetadataId,
                TransferId = transfer.TransferId,
                ErrorMessage = excuse,
            }, cancellationToken);

            fileTransferService.RemoveTransfer(transfer.TransferId);
        }
    }

    private async Task WentOffline(RoomWentOfflineEvent eventMessage, CancellationToken cancellationToken)
    {
        var activeTransfers = fileTransferService.GetActiveTransfers();
        foreach (var transfer in activeTransfers.Where(x => x.RoomId == eventMessage.RoomId))
        {
            const string excuse = "Комната была закрыта";

            logger.Log($"Ошибка при передаче файла из потока {transfer.TransferId}: {excuse}");

            await eventBus.PublishAsync(new FileTransferFailedEvent
            {
                RoomId = eventMessage.RoomId,
                SenderId = transfer.SenderId,
                FileMetadataId = transfer.FileMetadataId,
                TransferId = transfer.TransferId,
                ErrorMessage = excuse,
            }, cancellationToken);

            fileTransferService.RemoveTransfer(transfer.TransferId);
        }
    }

    private async Task OnMessageDeleted(MessageDeletedEvent eventMessage, CancellationToken cancellationToken)
    {
        var activeTransfers = fileTransferService.GetActiveTransfers();
        foreach (var transfer in activeTransfers.Where(x => x.FileMetadataId == eventMessage.MessageId))
        {
            var excuse = $"Сообщения файла {transfer.FileName} было удалено";

            if (registry.IsHosting(eventMessage.RoomId) && transfer.Direction == FileTransferDirection.Download)
            {
                await errorHandler.SendErrorAsync(excuse, transfer.SenderId, eventMessage.RoomId);
            }

            logger.Log($"Ошибка при передаче файла из потока {transfer.TransferId}: {excuse}");

            await eventBus.PublishAsync(new FileTransferFailedEvent
            {
                RoomId = eventMessage.RoomId,
                SenderId = transfer.SenderId,
                FileMetadataId = transfer.FileMetadataId,
                TransferId = transfer.TransferId,
                ErrorMessage = excuse,
            }, cancellationToken);

            fileTransferService.RemoveTransfer(transfer.TransferId);
        }

        if (registry.IsHosting(eventMessage.RoomId)
            && fileTransferService.TryGetFileMetadata(eventMessage.MessageId, out var metadataInfo)
            && metadataInfo.IsStoredOnServer)
        {
            logger.Log($"Удаляю файл {metadataInfo.FileName} из хранилища комнаты {eventMessage.RoomId}");
            await fileStorageService.DeleteFileAsync(eventMessage.RoomId, metadataInfo.FileName, cancellationToken);
            fileQuotaService.ClearRoom(eventMessage.RoomId);
        }

        fileTransferService.RemoveFileMetadata(eventMessage.MessageId);
    }

    Task IHostedService.StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
