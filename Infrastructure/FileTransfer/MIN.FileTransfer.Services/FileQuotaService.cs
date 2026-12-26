using System.Collections.Concurrent;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Events;
using MIN.FileTransfer.Events;
using MIN.FileTransfer.Services.Contracts.Interfaces;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Helpers.Contracts.Models.Enums;

namespace MIN.FileTransfer.Services;

/// <inheritdoc cref="IFileQuotaService"/>
public sealed class FileQuotaService : IFileQuotaService
{
    private readonly IFileStorageService fileStorageService;
    private readonly ILoggerProvider logger;
    private readonly ConcurrentDictionary<Guid, (int Count, long Bytes)> cachedQuotas = new();
    private readonly ConcurrentDictionary<Guid, (int Count, long Bytes)> pendingByRoom = new();
    private readonly ConcurrentDictionary<Guid, long> pendingBytesByFileId = new();
    private readonly ConcurrentDictionary<Guid, HashSet<Guid>> pendingFileIdsByRoom = new();

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="FileQuotaService"/>
    /// </summary>
    public FileQuotaService(IFileStorageService fileStorageService,
        IEventBus eventBus,
        ILoggerProvider logger)
    {
        this.fileStorageService = fileStorageService;
        this.logger = logger;

        eventBus.Subscribe<FileTransferCompletedEvent>(OnTransferCompleted);
        eventBus.Subscribe<FileTransferFailedEvent>(OnTransferFailed);
        eventBus.Subscribe<RoomWentOfflineEvent>(OnRoomOffline);
    }

    bool IFileQuotaService.TryReserveFileSlot(Guid roomId, long incomingFileSize, Guid fileMetadataId, RoomLimits limits, out string? errorMessage)
    {
        errorMessage = null;
        var reservedBytes = Math.Max(incomingFileSize, 0);

        if (limits.MaxFileSizeBytes > 0 && incomingFileSize > limits.MaxFileSizeBytes)
        {
            errorMessage = $"Файл превышает максимальный размер {FormatBytes(limits.MaxFileSizeBytes)}";
            return false;
        }

        if (pendingBytesByFileId.ContainsKey(fileMetadataId))
        {
            return true;
        }

        var (fileCount, totalBytes) = cachedQuotas.GetOrAdd(roomId, ScanRoomDirectory);
        var (pendingCount, pendingBytes) = pendingByRoom.GetOrAdd(roomId, _ => (0, 0L));

        if (limits.MaxFileCount > 0 && fileCount + pendingCount >= limits.MaxFileCount)
        {
            errorMessage = $"В комнате достигнут лимит файлов ({limits.MaxFileCount})";
            return false;
        }

        if (limits.MaxTotalStorageBytes > 0 && totalBytes + pendingBytes + reservedBytes > limits.MaxTotalStorageBytes)
        {
            errorMessage = $"В комнате достигнут лимит хранилища {FormatBytes(limits.MaxTotalStorageBytes)}";
            return false;
        }

        pendingByRoom[roomId] = (pendingCount + 1, pendingBytes + reservedBytes);
        pendingBytesByFileId[fileMetadataId] = reservedBytes;

        var pendingFileIds = pendingFileIdsByRoom.GetOrAdd(roomId, _ => []);
        lock (pendingFileIds)
        {
            pendingFileIds.Add(fileMetadataId);
        }

        return true;
    }

    void IFileQuotaService.ClearRoom(Guid roomId)
    {
        cachedQuotas.TryRemove(roomId, out _);
        pendingByRoom.TryRemove(roomId, out _);
    }

    /// <summary>
    /// Снять резерв слота; если файл сохранился — сбросить кеш для пересчёта
    /// </summary>
    private void ReleaseFileReservation(Guid roomId, Guid? fileMetadataId, bool fileWasStored)
    {
        if (fileMetadataId.HasValue && pendingBytesByFileId.TryRemove(fileMetadataId.Value, out var reservedBytes))
        {
            var pending = pendingByRoom.GetOrAdd(roomId, _ => (0, 0L));
            pendingByRoom[roomId] = (pending.Count - 1, pending.Bytes - reservedBytes);

            if (pendingFileIdsByRoom.TryGetValue(roomId, out var pendingFileIds))
            {
                lock (pendingFileIds)
                {
                    pendingFileIds.Remove(fileMetadataId.Value);
                }
            }
        }

        if (fileWasStored)
        {
            cachedQuotas.TryRemove(roomId, out _);
        }
    }

    private Task OnTransferCompleted(FileTransferCompletedEvent e, CancellationToken ct)
    {
        ReleaseFileReservation(e.RoomId, e.FileMetadataId, fileWasStored: e.FilePath != null);
        return Task.CompletedTask;
    }

    private Task OnTransferFailed(FileTransferFailedEvent e, CancellationToken ct)
    {
        ReleaseFileReservation(e.RoomId, e.FileMetadataId, fileWasStored: false);
        return Task.CompletedTask;
    }

    private Task OnRoomOffline(RoomWentOfflineEvent eventMessage, CancellationToken ct)
    {
        cachedQuotas.TryRemove(eventMessage.RoomId, out _);
        pendingByRoom.TryRemove(eventMessage.RoomId, out _);

        if (!pendingFileIdsByRoom.TryRemove(eventMessage.RoomId, out var pendingFileIds))
        {
            return Task.CompletedTask;
        }

        lock (pendingFileIds)
        {
            foreach (var fileMetadataId in pendingFileIds)
            {
                pendingBytesByFileId.TryRemove(fileMetadataId, out _);
            }
        }

        return Task.CompletedTask;
    }

    private (int Count, long Bytes) ScanRoomDirectory(Guid roomId)
    {
        var roomDirectory = fileStorageService.GetRoomDirectory(roomId);
        if (!Directory.Exists(roomDirectory))
        {
            return (0, 0);
        }

        var count = 0;
        long totalBytes = 0;
        foreach (var file in Directory.EnumerateFiles(roomDirectory))
        {
            try
            {
                count++;
                totalBytes += new FileInfo(file).Length;
            }
            catch (Exception ex)
            {
                logger.Log($"Не удалось учесть файл {file} в квоте комнаты {roomId}: {ex.Message}", LogLevel.Warning);
            }
        }

        return (count, totalBytes);
    }

    private static string FormatBytes(long bytes)
    {
        const long gigabyte = 1024L * 1024 * 1024;
        const long megabyte = 1024L * 1024;

        return bytes >= gigabyte
            ? $"{(double)bytes / gigabyte:F1} ГБ"
            : $"{(double)bytes / megabyte:F1} МБ";
    }
}
