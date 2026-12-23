﻿using FluentAssertions;
using FluentAssertions.Execution;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Services;
using MIN.Core.Streaming.Contracts.Events.Receiving;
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
/// Тесты проверки соответствия размера полученного файла заявленному
/// </summary>
public class FileTransferSizeValidationTests : IDisposable
{
    private readonly TestIdentityDataPathProvider paths = new();
    private readonly TestLoggerProvider logger = new();
    private readonly IEventBus eventBus;
    private readonly IFileStorageService storage;
    private readonly IFileTransferService service;
    private readonly Mock<IChunkBufferAssembler> assembler = new();
    private readonly Guid roomId = Guid.NewGuid();
    private readonly Guid transferId = Guid.NewGuid();
    private readonly string tempFilePath;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="FileTransferSizeValidationTests"/>
    /// </summary>
    public FileTransferSizeValidationTests()
    {
        eventBus = new InMemoryEventBus(logger);
        storage = new FileStorageService(paths, logger);
        service = new FileTransferService(
            eventBus,
            assembler.Object,
            new Mock<IStreamManager>().Object,
            storage,
            logger);

        tempFilePath = Path.Combine(Path.GetTempPath(), $"min_quota_test_{Guid.NewGuid()}");
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (File.Exists(tempFilePath))
        {
            File.Delete(tempFilePath);
        }

        paths.Dispose();
    }

    /// <summary>
    /// Raw-файл больше заявленного размера отклоняется и не попадает в хранилище комнаты
    /// </summary>
    [Fact]
    public async Task AssembledRawFileShouldRejectSizeMismatch()
    {
        // Arrange
        RegisterTransfer(declaredFileSize: 100);
        WriteTempFile(length: 300);

        using var failed = new EventCapture<FileTransferFailedEvent>(eventBus);
        using var completed = new EventCapture<FileTransferCompletedEvent>(eventBus);

        // Act
        assembler.Raise(a => a.MessageAssembled += null,
            new MessageAssembledEventArgs
            {
                StreamId = transferId,
                RoomId = roomId,
                ConnectionId = Guid.NewGuid(),
                FilePath = tempFilePath,
                IsRawPayload = true,
            },
            CancellationToken.None);

        await failed.WaitAsync();

        // Assert
        using (new AssertionScope())
        {
            failed.Events.Should().ContainSingle().Which.ErrorMessage.Should().Contain("не совпадает");
            completed.Events.Should().BeEmpty();
            File.Exists(tempFilePath).Should().BeFalse();
            storage.GetFilePath(roomId, "file.bin").Should().BeNull();
        }
    }

    /// <summary>
    /// Raw-файл совпадающего размера сохраняется в хранилище комнаты
    /// </summary>
    [Fact]
    public async Task AssembledRawFileShouldSaveWhenSizeMatches()
    {
        // Arrange
        RegisterTransfer(declaredFileSize: 300);
        WriteTempFile(length: 300);

        using var completed = new EventCapture<FileTransferCompletedEvent>(eventBus);
        using var failed = new EventCapture<FileTransferFailedEvent>(eventBus);

        // Act
        assembler.Raise(a => a.MessageAssembled += null,
            new MessageAssembledEventArgs
            {
                StreamId = transferId,
                RoomId = roomId,
                ConnectionId = Guid.NewGuid(),
                FilePath = tempFilePath,
                IsRawPayload = true,
            },
            CancellationToken.None);

        await completed.WaitAsync();
        await TestWait.UntilAsync(() => storage.GetFilePath(roomId, "file.bin") != null);

        // Assert
        using (new AssertionScope())
        {
            failed.Events.Should().BeEmpty();
            storage.GetFilePath(roomId, "file.bin").Should().NotBeNull();
        }
    }

    /// <summary>
    /// Данные в памяти (raw-поток одним пакетом) больше заявленного размера отклоняются до сохранения
    /// </summary>
    [Fact]
    public async Task AssembledDataShouldRejectSizeMismatch()
    {
        // Arrange
        RegisterTransfer(declaredFileSize: 100);

        using var failed = new EventCapture<FileTransferFailedEvent>(eventBus);
        using var completed = new EventCapture<FileTransferCompletedEvent>(eventBus);

        // Act
        assembler.Raise(a => a.MessageAssembled += null,
            new MessageAssembledEventArgs
            {
                StreamId = transferId,
                RoomId = roomId,
                ConnectionId = Guid.NewGuid(),
                Data = new byte[300],
                IsRawPayload = true,
            },
            CancellationToken.None);

        await failed.WaitAsync(1);

        // Assert
        using (new AssertionScope())
        {
            failed.Events.Should().ContainSingle().Which.ErrorMessage.Should().Contain("не совпадает");
            completed.Events.Should().BeEmpty();
            storage.GetFilePath(roomId, "file.bin").Should().BeNull();
        }
    }

    /// <summary>
    /// Зарегистрировать передачу с заявленным размером файла
    /// </summary>
    private void RegisterTransfer(long? declaredFileSize)
    {
        service.RegisterTransfer(new TransferInfo
        {
            TransferId = transferId,
            FileMetadataId = Guid.NewGuid(),
            RoomId = roomId,
            SenderId = Guid.NewGuid(),
            Direction = FileTransferDirection.Upload,
            FileName = "file.bin",
            FileSize = declaredFileSize,
        });
    }

    /// <summary>
    /// Создать временный файл заданной длины
    /// </summary>
    private void WriteTempFile(int length)
    {
        File.WriteAllBytes(tempFilePath, new byte[length]);
    }
}
