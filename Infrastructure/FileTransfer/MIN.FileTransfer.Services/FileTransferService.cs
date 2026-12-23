using System.Collections.Concurrent;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Streaming.Contracts.Events;
using MIN.Core.Streaming.Contracts.Events.Receiving;
using MIN.Core.Streaming.Contracts.Events.Sending;
using MIN.Core.Streaming.Contracts.Interfaces;
using MIN.FileTransfer.Events;
using MIN.FileTransfer.Services.Contracts.Interfaces;
using MIN.FileTransfer.Services.Contracts.Models;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Helpers.Contracts.Models.Enums;

namespace MIN.FileTransfer.Services;

/// <inheritdoc cref="IFileTransferService"/>
public sealed class FileTransferService : IFileTransferService, IDisposable
{
    private readonly IEventBus eventBus;
    private readonly IChunkBufferAssembler chunkBufferAssembler;
    private readonly IStreamManager streamManager;
    private readonly IFileStorageService fileStorageService;
    private readonly ILoggerProvider logger;
    private readonly ConcurrentDictionary<Guid, TransferInfo> activeTransfers = new();
    private readonly ConcurrentDictionary<Guid, string> pendingMetadata = new();
    private readonly ConcurrentDictionary<Guid, FileMetadataInfo> fileMetadataRegistry = new();
    private bool disposed;

    /// <summary>
    /// Максимальное количество записей в реестре метаданных файлов
    /// </summary>
    private const int MaximumRegisteredFileMetadata = 500;

    private readonly ConcurrentQueue<Guid> fileMetadataOrder = new();

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="FileTransferService"/>
    /// </summary>
    public FileTransferService(IEventBus eventBus,
        IChunkBufferAssembler chunkBufferAssembler,
        IStreamManager streamManager,
        IFileStorageService fileStorageService,
        ILoggerProvider logger)
    {
        this.eventBus = eventBus;
        this.chunkBufferAssembler = chunkBufferAssembler;
        this.streamManager = streamManager;
        this.fileStorageService = fileStorageService;
        this.logger = logger;

        chunkBufferAssembler.MessageAssembled += OnMessageAssembled;
        chunkBufferAssembler.ChunkReceived += OnChunkReceived;
        chunkBufferAssembler.OnStreamFailed += OnStreamFailed;

        streamManager.ChunkSended += OnChunkSent;
        streamManager.OnStreamFailed += OnStreamFailed;
        streamManager.OnStreamCompleted += OnStreamCompleted;
    }

    void IFileTransferService.RegisterTransfer(TransferInfo info)
    {
        logger.Log($"Регистрирую transfer: TransferId={info.TransferId}, Room={info.RoomId}, Direction={info.Direction}, File={info.FileName}");
        activeTransfers[info.TransferId] = info;
    }

    /// <inheritdoc />
    public bool TryGetTransferInfo(Guid transferId, out TransferInfo info)
        => activeTransfers.TryGetValue(transferId, out info!);

    IEnumerable<TransferInfo> IFileTransferService.GetActiveTransfers()
        => activeTransfers.Values;

    /// <inheritdoc />
    public void RemoveTransfer(Guid transferId)
    {
        logger.Log($"Удаляю transfer {transferId}");
        if (activeTransfers.TryRemove(transferId, out var info))
        {
            info.SubscriptionToken?.Dispose();
            chunkBufferAssembler.TryRemoveStream(transferId);
            info.CancellationTokenSource?.Cancel();
        }
        pendingMetadata.TryRemove(transferId, out _);
    }

    void IFileTransferService.RegisterPendingMetadata(Guid transferId, string fileName)
    {
        logger.Log($"Регистрирую pending метаданные: TransferId={transferId}, File={fileName}");
        pendingMetadata[transferId] = fileName;
    }

    void IFileTransferService.RegisterFileMetadata(Guid fileMetadataId, Guid roomId, string fileName, string? originalFilePath)
    {
        logger.Log($"Регистрирую метаданные файла: FileId={fileMetadataId}, Room={roomId}, File={fileName}, Path={originalFilePath ?? "RoomFiles"}");
        fileMetadataRegistry[fileMetadataId] = new FileMetadataInfo
        {
            FileMetadataId = fileMetadataId,
            RoomId = roomId,
            FileName = fileName,
            OriginalPath = originalFilePath,
            IsStoredOnServer = originalFilePath == null,
        };

        fileMetadataOrder.Enqueue(fileMetadataId);

        while (fileMetadataRegistry.Count > MaximumRegisteredFileMetadata && fileMetadataOrder.TryDequeue(out var oldestId))
        {
            fileMetadataRegistry.TryRemove(oldestId, out _);
        }
    }

    bool IFileTransferService.TryGetFileMetadata(Guid fileMetadataId, out FileMetadataInfo info)
        => fileMetadataRegistry.TryGetValue(fileMetadataId, out info!);

    void IFileTransferService.RemoveFileMetadata(Guid fileMetadataId)
    {
        if (fileMetadataRegistry.TryRemove(fileMetadataId, out _))
        {
            logger.Log($"Удаляю метаданные файла {fileMetadataId}");
        }
    }

    private async Task OnMessageAssembled(MessageAssembledEventArgs e, CancellationToken cancellationToken)
    {
        if (!e.IsRawPayload)
        {
            return;
        }

        if (e.FilePath == null)
        {
            await OnFileDataReceivedAsync(e.StreamId, e.Data ?? [], cancellationToken);
        }
        else
        {
            await OnRawFileReceivedAsync(e.StreamId, e.FilePath, cancellationToken);
        }

        logger.Log($"Сообщение собрано: StreamId={e.StreamId}, Size={e.Data?.Length ?? 0} байт");
    }

    private async Task OnStreamCompleted(StreamCompletedEventArgs e, CancellationToken cancellationToken)
    {
        if (!e.IsRawPayload)
        {
            return;
        }

        if (!TryGetTransferInfo(e.StreamId, out var info))
        {
            logger.Log($"Получены данные для неизвестного transfer {e.StreamId}, игнорирую");
            return;
        }

        await eventBus.PublishAsync(new FileTransferCompletedEvent
        {
            RoomId = info.RoomId,
            FileMetadataId = info.FileMetadataId,
            SenderId = info.SenderId,
        }, cancellationToken);
    }

    private async Task OnFileDataReceivedAsync(Guid transferId, byte[] data, CancellationToken cancellationToken = default)
    {
        if (!TryGetTransferInfo(transferId, out var info))
        {
            logger.Log($"Получены данные для неизвестного transfer {transferId}, игнорирую");
            return;
        }

        logger.Log($"Сохраняю файл {info.FileName} ({data.Length} байт) для transfer {transferId}");

        try
        {
            if (info.FileSize.HasValue && data.Length != info.FileSize.Value)
            {
                logger.Log($"Размер полученных данных {data.Length} байт не совпадает с заявленным {info.FileSize.Value} для transfer {transferId} — отклоняю", LogLevel.Warning);

                await eventBus.PublishAsync(new FileTransferFailedEvent
                {
                    RoomId = info.RoomId,
                    SenderId = info.SenderId,
                    FileMetadataId = info.FileMetadataId,
                    TransferId = transferId,
                    ErrorMessage = "Размер полученного файла не совпадает с заявленным",
                }, cancellationToken);

                RemoveTransfer(transferId);
                return;
            }

            await using var ms = new MemoryStream(data);
            var finalFileName = await fileStorageService.SaveFileAsync(info.RoomId, ms, info.FileName, cancellationToken);

            await eventBus.PublishAsync(new FileTransferAssemblingEvent
            {
                RoomId = info.RoomId,
                FileMetadataId = info.FileMetadataId,
                SenderId = info.SenderId,
            }, cancellationToken);

            var filePath = fileStorageService.GetFilePath(info.RoomId, finalFileName) ?? string.Empty;
            logger.Log($"Файл сохранён: {finalFileName} → {filePath}");

            await eventBus.PublishAsync(new FileTransferCompletedEvent
            {
                RoomId = info.RoomId,
                FileMetadataId = info.FileMetadataId,
                SenderId = info.SenderId,
                FilePath = filePath,
            }, cancellationToken);

            RemoveTransfer(transferId);

            await eventBus.PublishAsync(new FilePendingMetaDataReceivedEvent()
            {
                TransferId = transferId,
                FilePath = filePath,
            }, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.Log($"Ошибка при сохранении файла из потока {transferId}: {ex.Message}");

            await eventBus.PublishAsync(new FileTransferFailedEvent
            {
                RoomId = info.RoomId,
                SenderId = info.SenderId,
                ErrorMessage = ex.Message,
            }, cancellationToken);

            RemoveTransfer(transferId);
        }
    }

    private async Task OnRawFileReceivedAsync(Guid transferId, string tempFilePath, CancellationToken cancellationToken = default)
    {
        if (!TryGetTransferInfo(transferId, out var info))
        {
            logger.Log($"Получены данные для неизвестного transfer {transferId}, игнорирую");
            File.Delete(tempFilePath);
            return;
        }

        var fileSize = new FileInfo(tempFilePath).Length;

        if (info.FileSize.HasValue && fileSize != info.FileSize.Value)
        {
            logger.Log($"Размер полученного файла {fileSize} байт не совпадает с заявленным {info.FileSize.Value} для transfer {transferId} — отклоняю", LogLevel.Warning);
            File.Delete(tempFilePath);

            await eventBus.PublishAsync(new FileTransferFailedEvent
            {
                RoomId = info.RoomId,
                SenderId = info.SenderId,
                FileMetadataId = info.FileMetadataId,
                TransferId = transferId,
                ErrorMessage = "Размер полученного файла не совпадает с заявленным",
            }, cancellationToken);

            RemoveTransfer(transferId);
            return;
        }

        logger.Log($"Перемещаю файл {info.FileName} ({fileSize} байт) из временного пути для transfer {transferId}");

        var movingCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken,
            info.CancellationTokenSource?.Token ?? CancellationToken.None);

        try
        {
            var finalFileName = await fileStorageService.MoveTempFileToRoomAsync(info.RoomId, tempFilePath, info.FileName, movingCts.Token);

            await eventBus.PublishAsync(new FileTransferAssemblingEvent
            {
                RoomId = info.RoomId,
                FileMetadataId = info.FileMetadataId,
                SenderId = info.SenderId,
            }, movingCts.Token);

            var filePath = fileStorageService.GetFilePath(info.RoomId, finalFileName) ?? string.Empty;
            logger.Log($"Файл сохранён: {finalFileName} → {filePath}");

            await eventBus.PublishAsync(new FileTransferCompletedEvent
            {
                RoomId = info.RoomId,
                FileMetadataId = info.FileMetadataId,
                SenderId = info.SenderId,
                FilePath = filePath,
            }, movingCts.Token);

            RemoveTransfer(transferId);
            pendingMetadata.TryRemove(transferId, out _);

            await eventBus.PublishAsync(new FilePendingMetaDataReceivedEvent()
            {
                TransferId = transferId,
                FilePath = filePath,
            }, movingCts.Token);
        }
        catch (Exception ex)
        {
            logger.Log($"Ошибка при перемещении файла из временного пути {transferId}: {ex.Message}");

            await eventBus.PublishAsync(new FileTransferFailedEvent
            {
                RoomId = info.RoomId,
                SenderId = info.SenderId,
                ErrorMessage = ex.Message,
            }, movingCts.Token);

            RemoveTransfer(transferId);
        }
    }

    private async Task OnStreamFailed(StreamFailedEventArgs e, CancellationToken cancellationToken)
    {
        logger.Log($"Ошибка при передачи файла из потока {e.StreamId}: {e.ErrorMessage}");

        if (TryGetTransferInfo(e.StreamId, out var info))
        {
            await eventBus.PublishAsync(new FileTransferFailedEvent
            {
                RoomId = info.RoomId,
                SenderId = info.SenderId,
                ErrorMessage = e.ErrorMessage,
            }, cancellationToken);

            RemoveTransfer(info.TransferId);
        }
    }

    private async Task OnChunkSent(ChunkSendedEventArgs e, CancellationToken cancellationToken)
    {
        if (!activeTransfers.TryGetValue(e.StreamId, out _))
        {
            return;
        }

        await eventBus.PublishAsync(new FileTransferProgressEvent
        {
            RoomId = e.RoomId,
            BytesReceived = e.ReceivedBytes,
        }, cancellationToken);
    }

    private async Task OnChunkReceived(ChunkReceivedEventArgs e, CancellationToken cancellationToken)
    {
        if (!activeTransfers.TryGetValue(e.StreamId, out _))
        {
            return;
        }

        await eventBus.PublishAsync(new FileTransferProgressEvent
        {
            RoomId = e.RoomId,
            BytesReceived = e.ReceivedBytes,
        }, cancellationToken);
    }

    /// <inheritdoc cref="IDisposable.Dispose"/>
    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        chunkBufferAssembler.MessageAssembled -= OnMessageAssembled;
        chunkBufferAssembler.ChunkReceived -= OnChunkReceived;
        chunkBufferAssembler.OnStreamFailed -= OnStreamFailed;
        streamManager.ChunkSended -= OnChunkSent;
        streamManager.OnStreamCompleted -= OnStreamCompleted;
        streamManager.OnStreamFailed -= OnStreamFailed;
        activeTransfers.Clear();
        pendingMetadata.Clear();
        fileMetadataRegistry.Clear();
        fileMetadataOrder.Clear();
    }
}
