﻿using System.Collections.Concurrent;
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

    bool IFileQuotaService.TryCheckFileAllowed(Guid roomId, long incomingFileSize, RoomLimits limits, out string? errorMessage)
    {
        errorMessage = null;

        if (limits.MaxFileSizeBytes > 0 && incomingFileSize > limits.MaxFileSizeBytes)
        {
            errorMessage = $"Файл превышает максимальный размер {FormatBytes(limits.MaxFileSizeBytes)}";
            return false;
        }

        var (fileCount, totalBytes) = cachedQuotas.GetOrAdd(roomId, ScanRoomDirectory);

        if (limits.MaxFileCount > 0 && fileCount >= limits.MaxFileCount)
        {
            errorMessage = $"В комнате достигнут лимит файлов ({limits.MaxFileCount})";
            return false;
        }

        if (limits.MaxTotalStorageBytes <= 0 || totalBytes + Math.Max(incomingFileSize, 0) <= limits.MaxTotalStorageBytes)
        {
            return true;
        }

        errorMessage = $"В комнате достигнут лимит хранилища {FormatBytes(limits.MaxTotalStorageBytes)}";
        return false;
    }

    void IFileQuotaService.ClearRoom(Guid roomId)
        => cachedQuotas.TryRemove(roomId, out _);

    private Task OnTransferCompleted(FileTransferCompletedEvent e, CancellationToken ct)
    {
        if (e.FilePath != null)
        {
            cachedQuotas.TryRemove(e.RoomId, out _);
        }
        return Task.CompletedTask;
    }

    private Task OnTransferFailed(FileTransferFailedEvent e, CancellationToken ct)
    {
        cachedQuotas.TryRemove(e.RoomId, out _);
        return Task.CompletedTask;
    }

    private Task OnRoomOffline(RoomWentOfflineEvent eventMessage, CancellationToken ct)
    {
        cachedQuotas.TryRemove(eventMessage.RoomId, out _);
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
