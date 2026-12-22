﻿using FluentAssertions;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Events;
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
    public void TryReserveShouldRejectOversizeFile()
    {
        // Act
        var allowed = service.TryReserveFileSlot(roomId, 300, Guid.NewGuid(),
            new RoomLimits { MaxFileSizeBytes = 200 }, out var error);

        // Assert
        allowed.Should().BeFalse();
        error.Should().Contain("размер");
    }

    /// <summary>
    /// При отключённых лимитах принимается всё
    /// </summary>
    [Fact]
    public void TryReserveShouldAllowWithDisabledLimits()
    {
        // Act
        var allowed = service.TryReserveFileSlot(roomId, 100_000, Guid.NewGuid(), new RoomLimits(), out var error);

        // Assert
        allowed.Should().BeTrue();
        error.Should().BeNull();
    }

    /// <summary>
    /// Лимит количества файлов учитывает уже сохранённые файлы
    /// </summary>
    [Fact]
    public void TryReserveShouldAccountExistingFileCount()
    {
        // Arrange
        SaveFiles(2);

        // Act
        var rejected = service.TryReserveFileSlot(roomId, 10, Guid.NewGuid(),
            new RoomLimits { MaxFileCount = 2 }, out var countError);
        var allowed = service.TryReserveFileSlot(roomId, 10, Guid.NewGuid(),
            new RoomLimits { MaxFileCount = 3 }, out _);

        // Assert
        rejected.Should().BeFalse();
        countError.Should().Contain("лимит файлов");
        allowed.Should().BeTrue();
    }

    /// <summary>
    /// Лимит хранилища учитывает суммарный размер сохранённых файлов
    /// </summary>
    [Fact]
    public async Task TryReserveShouldAccountTotalStorage()
    {
        // Arrange
        await SaveFile("хранилище.bin", contentLength: 100);

        // Act
        var rejected = service.TryReserveFileSlot(roomId, 100, Guid.NewGuid(),
            new RoomLimits { MaxTotalStorageBytes = 150 }, out var storageError);
        var allowed = service.TryReserveFileSlot(roomId, 40, Guid.NewGuid(),
            new RoomLimits { MaxTotalStorageBytes = 150 }, out _);

        // Assert
        rejected.Should().BeFalse();
        storageError.Should().Contain("хранилища");
        allowed.Should().BeTrue();
    }

    /// <summary>
    /// В полёте находящиеся предложения учитываются: второй файл при лимите 1 отклоняется
    /// до завершения передачи первого
    /// </summary>
    [Fact]
    public void TryReserveShouldAccountPendingReservations()
    {
        // Arrange
        var limits = new RoomLimits { MaxFileCount = 1 };
        var firstFileId = Guid.NewGuid();

        // Act
        var first = service.TryReserveFileSlot(roomId, 10, firstFileId, limits, out _);
        var second = service.TryReserveFileSlot(roomId, 10, Guid.NewGuid(), limits, out var error);

        // Assert
        first.Should().BeTrue();
        second.Should().BeFalse();
        error.Should().Contain("лимит файлов");
    }

    /// <summary>
    /// Повторное резервирование того же файла не занимает второй слот
    /// </summary>
    [Fact]
    public void TryReserveShouldBeIdempotentForSameFile()
    {
        // Arrange
        var limits = new RoomLimits { MaxFileCount = 1 };
        var fileId = Guid.NewGuid();

        // Act
        var first = service.TryReserveFileSlot(roomId, 10, fileId, limits, out _);
        var duplicate = service.TryReserveFileSlot(roomId, 10, fileId, limits, out _);
        var other = service.TryReserveFileSlot(roomId, 10, Guid.NewGuid(), limits, out _);

        // Assert
        first.Should().BeTrue();
        duplicate.Should().BeTrue();
        other.Should().BeFalse();
    }

    /// <summary>
    /// Завершённая передача освобождает резерв и попадает в учтённые файлы
    /// </summary>
    [Fact]
    public async Task CompletedShouldCommitFileAndReleaseReservation()
    {
        // Arrange
        var limits = new RoomLimits { MaxFileCount = 1 };
        var fileId = Guid.NewGuid();
        service.TryReserveFileSlot(roomId, 10, fileId, limits, out _);
        var filePath = await SaveFile("передан.bin", contentLength: 50);

        // Act
        await eventBus.PublishAsync(new FileTransferCompletedEvent
        {
            RoomId = roomId,
            FileMetadataId = fileId,
            SenderId = Guid.NewGuid(),
            FilePath = filePath,
        });
        var rejectedAfterCommit = service.TryReserveFileSlot(roomId, 10, Guid.NewGuid(), limits, out var error);
        var allowedWithHigherLimit = service.TryReserveFileSlot(roomId, 10, Guid.NewGuid(),
            new RoomLimits { MaxFileCount = 2 }, out _);

        // Assert
        rejectedAfterCommit.Should().BeFalse();
        error.Should().Contain("лимит файлов");
        allowedWithHigherLimit.Should().BeTrue();
    }

    /// <summary>
    /// Завершение без файла на диске только снимает резерв, не увеличивая учёт
    /// </summary>
    [Fact]
    public async Task CompletedWithoutFileShouldOnlyReleaseReservation()
    {
        // Arrange
        var limits = new RoomLimits { MaxFileCount = 1 };
        var fileId = Guid.NewGuid();
        service.TryReserveFileSlot(roomId, 10, fileId, limits, out _);

        // Act
        await eventBus.PublishAsync(new FileTransferCompletedEvent
        {
            RoomId = roomId,
            FileMetadataId = fileId,
            SenderId = Guid.NewGuid(),
        });
        var allowed = service.TryReserveFileSlot(roomId, 10, Guid.NewGuid(), limits, out _);

        // Assert
        allowed.Should().BeTrue();
    }

    /// <summary>
    /// Ошибка передачи снимает резерв без попадания файла в учёт
    /// </summary>
    [Fact]
    public async Task FailedShouldReleaseReservationWithoutCommit()
    {
        // Arrange
        var limits = new RoomLimits { MaxFileCount = 1 };
        var fileId = Guid.NewGuid();
        service.TryReserveFileSlot(roomId, 10, fileId, limits, out _);

        // Act
        await eventBus.PublishAsync(new FileTransferFailedEvent
        {
            RoomId = roomId,
            FileMetadataId = fileId,
            TransferId = Guid.NewGuid(),
            SenderId = Guid.NewGuid(),
            ErrorMessage = "ошибка",
        });
        var allowed = service.TryReserveFileSlot(roomId, 10, Guid.NewGuid(), limits, out _);

        // Assert
        allowed.Should().BeTrue();
    }

    /// <summary>
    /// Очистка комнаты сбрасывает и кеш учёта, и резервы
    /// </summary>
    [Fact]
    public void ClearRoomShouldResetPendingReservations()
    {
        // Arrange
        var limits = new RoomLimits { MaxFileCount = 1 };
        service.TryReserveFileSlot(roomId, 10, Guid.NewGuid(), limits, out _);

        // Act
        service.ClearRoom(roomId);
        var allowed = service.TryReserveFileSlot(roomId, 10, Guid.NewGuid(), limits, out _);

        // Assert
        allowed.Should().BeTrue();
    }

    /// <summary>
    /// Уход комнаты в оффлайн должен снимать резервы по файлам, а не только счётчики комнаты
    /// </summary>
    [Fact]
    public async Task RoomOfflineShouldReleasePendingFileReservations()
    {
        // Arrange
        var limits = new RoomLimits { MaxTotalStorageBytes = 150 };
        var firstFileId = Guid.NewGuid();
        var secondFileId = Guid.NewGuid();

        service.TryReserveFileSlot(roomId, 100, firstFileId, limits, out _);
        var rejected = service.TryReserveFileSlot(roomId, 100, secondFileId, limits, out var storageError);

        // Act
        await eventBus.PublishAsync(new RoomWentOfflineEvent { RoomId = roomId });
        var allowedAfterOffline = service.TryReserveFileSlot(roomId, 100, secondFileId, limits, out _);

        // Assert
        rejected.Should().BeFalse();
        storageError.Should().Contain("хранилища");
        allowedAfterOffline.Should().BeTrue();
    }

    /// <summary>
    /// Сохранить файлы в хранилище комнаты
    /// </summary>
    private void SaveFiles(int count, int contentLength = 10)
    {
        for (var i = 0; i < count; i++)
        {
            SaveFile($"файл-{Guid.NewGuid():N}.bin", contentLength).GetAwaiter().GetResult();
        }
    }

    /// <summary>
    /// Сохранить один файл и вернуть его путь
    /// </summary>
    private async Task<string> SaveFile(string fileName, int contentLength = 10)
    {
        await using var stream = new MemoryStream(new byte[contentLength]);
        var storedName = await storage.SaveFileAsync(roomId, stream, fileName, CancellationToken.None);
        return storage.GetFilePath(roomId, storedName)!;
    }
}
