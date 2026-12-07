using System.Collections.Concurrent;
 using FluentAssertions;
using MIN.Common.Core.Contracts.Interfaces;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Events;
using MIN.Core.Events.Services;
using MIN.Core.Services.Contracts.Interfaces.Moderation;
using MIN.Core.Stores.Contracts.Registries.Interfaces;
using MIN.Core.Stores.Registries;
using MIN.Core.Streaming.Contracts.Interfaces;
using MIN.FileTransfer.Events;
using MIN.FileTransfer.Services;
using MIN.FileTransfer.Services.Contracts.Interfaces;
using MIN.FileTransfer.Services.Contracts.Models;
using MIN.FileTransfer.Services.Contracts.Models.Enums;
using MIN.Tests.Common;
using Moq;
using Xunit;

namespace MIN.FileTransfer.Tests;

/// <summary>
/// Тесты сервиса отслеживания передач файлов
/// </summary>
public class FileMonitorServiceTests : IDisposable
{
    private readonly TestIdentityDataPathProvider paths = new();
    private readonly TestLoggerProvider logger = new();
    private readonly IEventBus eventBus;
    private readonly IFileStorageService storage;
    private readonly IFileTransferService fileTransferService;
    private readonly IFileQuotaService quota;
    private readonly Mock<INetworkErrorHandler> errorHandler = new();
    private readonly Guid roomId = Guid.NewGuid();

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="FileMonitorServiceTests"/>
    /// </summary>
    public FileMonitorServiceTests()
    {
        eventBus = new InMemoryEventBus(logger);
        storage = new FileStorageService(paths, logger);
        fileTransferService = new FileTransferService(eventBus,
            new Mock<IChunkBufferAssembler>().Object,
            new Mock<IStreamManager>().Object,
            storage, logger);
        quota = new FileQuotaService(storage, eventBus, logger);
        IRoomConnectionRegistry registry1 = new RoomConnectionRegistry();
        IHostedService monitor1 = new FileMonitorService(eventBus, registry1, errorHandler.Object,
            fileTransferService, storage, quota, logger);

        registry1.RegisterServerConnection(roomId, null);
        monitor1.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    /// <inheritdoc />
    public void Dispose() => paths.Dispose();

    /// <summary>
    /// Удаление сообщения файла стирает файл из хранилища и сбрасывает кеш квот
    /// </summary>
    [Fact]
    public async Task MessageDeletedShouldDeleteStoredFileAndResetQuota()
    {
        // Arrange
        var limits = new RoomLimits { MaxFileCount = 1 };
        await using (var stream = new MemoryStream(new byte[50]))
        {
            await storage.SaveFileAsync(roomId, stream, "удаляемый.bin", CancellationToken.None);
        }

        var metadataId = Guid.NewGuid();
        fileTransferService.RegisterFileMetadata(metadataId, roomId, "удаляемый.bin");

        quota.TryReserveFileSlot(roomId, 10, Guid.NewGuid(), limits, out _).Should().BeFalse();
        quota.TryReserveFileSlot(roomId, 10, Guid.NewGuid(), limits, out _).Should().BeFalse();

        // Act
        await eventBus.PublishAsync(new MessageDeletedEvent
        {
            MessageId = metadataId,
            RoomId = roomId,
            Message = null!,
        });

        // Assert
        storage.FileExists(roomId, "удаляемый.bin").Should().BeFalse();
        quota.TryReserveFileSlot(roomId, 10, Guid.NewGuid(), limits, out _).Should().BeTrue();
    }

    /// <summary>
    /// Событие ошибки передачи снимает transfer с учёта
    /// </summary>
    [Fact]
    public async Task FailedEventShouldRemoveTransfer()
    {
        // Arrange
        var transferId = Guid.NewGuid();
        fileTransferService.RegisterTransfer(new TransferInfo
        {
            TransferId = transferId,
            RoomId = roomId,
            SenderId = Guid.NewGuid(),
            Direction = FileTransferDirection.Upload,
            FileName = "падающий.bin",
        });

        // Act
        await eventBus.PublishAsync(new FileTransferFailedEvent
        {
            RoomId = roomId,
            TransferId = transferId,
            SenderId = Guid.NewGuid(),
            ErrorMessage = "ошибка",
        });

        // Assert
        fileTransferService.TryGetTransferInfo(transferId, out _).Should().BeFalse();
    }

    /// <summary>
    /// Удаление файла во время активной скачивающей передачи
    /// уведомляет загрузчика и снимает передачу
    /// </summary>
    [Fact]
    public async Task MessageDeletedShouldNotifyActiveDownloader()
    {
        // Arrange
        var metadataId = Guid.NewGuid();
        var downloaderId = Guid.NewGuid();
        var transferId = Guid.NewGuid();
        fileTransferService.RegisterTransfer(new TransferInfo
        {
            TransferId = transferId,
            FileMetadataId = metadataId,
            RoomId = roomId,
            SenderId = downloaderId,
            Direction = FileTransferDirection.Download,
            FileName = "докачка.bin",
        });
        var failed = new ConcurrentQueue<FileTransferFailedEvent>();
        eventBus.Subscribe<FileTransferFailedEvent>((e, _) =>
        {
            failed.Enqueue(e);
            return Task.CompletedTask;
        });

        // Act
        await eventBus.PublishAsync(new MessageDeletedEvent
        {
            MessageId = metadataId,
            RoomId = roomId,
            Message = null!,
        });

        // Assert
        errorHandler.Verify(x => x.SendErrorAsync(It.Is<string>(s => s.Contains("было удалено")), downloaderId, roomId, false, 5000), Times.Once);
        failed.Should().Contain(e => e.TransferId == transferId);
        fileTransferService.TryGetTransferInfo(transferId, out _).Should().BeFalse();
    }
}
