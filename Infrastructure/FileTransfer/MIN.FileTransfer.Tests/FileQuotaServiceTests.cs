﻿using FluentAssertions;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Services;
using MIN.FileTransfer.Events;
using MIN.FileTransfer.Services;
using MIN.FileTransfer.Services.Contracts.Interfaces;
using MIN.Tests.Common;
using Xunit;

namespace MIN.FileTransfer.Tests;

/// <summary>
/// Тесты квот на файлы комнаты
/// </summary>
public class FileQuotaServiceTests : IDisposable
{
    private readonly TestIdentityDataPathProvider paths = new();
    private readonly TestLoggerProvider logger = new();
    private readonly IEventBus eventBus;
    private readonly IFileStorageService storage;
    private readonly IFileQuotaService service;
    private readonly Guid roomId = Guid.NewGuid();

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="FileQuotaServiceTests"/>
    /// </summary>
    public FileQuotaServiceTests()
    {
        eventBus = new InMemoryEventBus(logger);
        storage = new FileStorageService(paths, logger);
        service = new FileQuotaService(storage, eventBus, logger);
    }

    /// <inheritdoc />
    public void Dispose() => paths.Dispose();

    /// <summary>
    /// Файл больше максимального размера отклоняется
    /// </summary>
    [Fact]
    public void TryCheckShouldRejectOversizeFile()
    {
        // Act
        var allowed = service.TryCheckFileAllowed(roomId, 300, new RoomLimits { MaxFileSizeBytes = 200 }, out var error);

        // Assert
        allowed.Should().BeFalse();
        error.Should().Contain("размер");
    }

    /// <summary>
    /// При отключённых лимитах принимается всё
    /// </summary>
    [Fact]
    public void TryCheckShouldAllowWithDisabledLimits()
    {
        // Act
        var allowed = service.TryCheckFileAllowed(roomId, 100_000, new RoomLimits(), out var error);

        // Assert
        allowed.Should().BeTrue();
        error.Should().BeNull();
    }

    /// <summary>
    /// Лимит количества файлов учитывает уже сохранённые файлы
    /// </summary>
    [Fact]
    public void TryCheckShouldAccountExistingFileCount()
    {
        // Arrange
        SaveFiles(2);

        // Act
        var rejected = service.TryCheckFileAllowed(roomId, 10, new RoomLimits { MaxFileCount = 2 }, out var countError);
        var allowed = service.TryCheckFileAllowed(roomId, 10, new RoomLimits { MaxFileCount = 3 }, out _);

        // Assert
        rejected.Should().BeFalse();
        countError.Should().Contain("лимит файлов");
        allowed.Should().BeTrue();
    }

    /// <summary>
    /// Лимит хранилища учитывает суммарный размер сохранённых файлов
    /// </summary>
    [Fact]
    public void TryCheckShouldAccountTotalStorage()
    {
        // Arrange
        SaveFiles(1, contentLength: 100);

        // Act
        var rejected = service.TryCheckFileAllowed(roomId, 100, new RoomLimits { MaxTotalStorageBytes = 150 }, out var storageError);
        var allowed = service.TryCheckFileAllowed(roomId, 40, new RoomLimits { MaxTotalStorageBytes = 150 }, out _);

        // Assert
        rejected.Should().BeFalse();
        storageError.Should().Contain("хранилища");
        allowed.Should().BeTrue();
    }

    /// <summary>
    /// Завершённая передача сбрасывает кеш и попадает в квоту
    /// </summary>
    [Fact]
    public async Task TryCheckShouldInvalidateCacheOnCompletedTransfer()
    {
        // Arrange
        var limits = new RoomLimits { MaxFileCount = 1 };

        // Act
        var allowedBefore = service.TryCheckFileAllowed(roomId, 10, limits, out _);
        var filePath = await SaveFileAsync(50);
        await eventBus.PublishAsync(new FileTransferCompletedEvent
        {
            RoomId = roomId,
            FileMetadataId = Guid.NewGuid(),
            SenderId = Guid.NewGuid(),
            FilePath = filePath,
        });
        var allowedAfter = service.TryCheckFileAllowed(roomId, 10, limits, out var error);

        // Assert
        allowedBefore.Should().BeTrue();
        allowedAfter.Should().BeFalse();
        error.Should().Contain("лимит файлов");
    }

    /// <summary>
    /// Сохранить файлы в хранилище комнаты
    /// </summary>
    private void SaveFiles(int count, int contentLength = 10)
    {
        for (var i = 0; i < count; i++)
        {
            SaveFileAsync(contentLength).GetAwaiter().GetResult();
        }
    }

    /// <summary>
    /// Сохранить один файл и вернуть его путь
    /// </summary>
    private async Task<string> SaveFileAsync(int contentLength)
    {
        using var stream = new MemoryStream(new byte[contentLength]);
        var fileName = await storage.SaveFileAsync(roomId, stream, $"файл-{Guid.NewGuid():N}.bin", CancellationToken.None);
        return storage.GetFilePath(roomId, fileName)!;
    }
}
