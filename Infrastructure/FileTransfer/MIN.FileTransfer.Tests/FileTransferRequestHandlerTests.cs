using System.Collections.Concurrent;
 using FluentAssertions;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Events.Contracts.Models;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Stores.Contracts.Models;
using MIN.FileTransfer.Events;
using MIN.FileTransfer.Messaging;
using MIN.FileTransfer.Services.Contracts.Models;
using MIN.FileTransfer.Services.Contracts.Models.Enums;
using MIN.Tests.Common;
using Moq;
using Xunit;

namespace MIN.FileTransfer.Tests;

/// <summary>
/// Тесты обработчика запросов передачи файлов
/// </summary>
public class FileTransferRequestHandlerTests : IDisposable
{
    private readonly FileTransferHandlerTestFactory factory = new();
    private readonly Guid roomId = Guid.NewGuid();
    private readonly Guid selfId = Guid.NewGuid();

    /// <inheritdoc />
    public void Dispose() => factory.Dispose();

    /// <summary>
    /// После успешной отправки файла downloader'у transfer снимается с учёта
    /// </summary>
    [Fact]
    public async Task DownloadShouldReleaseTransferAfterSuccessfulSend()
    {
        // Arrange
        var roomContext = CreateRoom();
        var downloaderId = Guid.NewGuid();
        roomContext.Participants.AddParticipant(new Participant { Id = downloaderId, Name = "Загрузчик" });

        await using (var stream = new MemoryStream(new byte[64]))
        {
            await factory.FileStorage.SaveFileAsync(roomId, stream, "отдача.bin", CancellationToken.None);
        }

        var metadataId = Guid.NewGuid();
        var storedName = factory.FileStorage.GetRoomDirectory(roomId) is { } _ // имя совпадает с сохранённым
            ? Directory.EnumerateFiles(factory.FileStorage.GetRoomDirectory(roomId)).First()
            : string.Empty;
        factory.FileTransferService.RegisterFileMetadata(metadataId, roomId, Path.GetFileName(storedName));

        var request = new FileTransferRequestMessage
        {
            TransferId = Guid.NewGuid(),
            SenderId = downloaderId,
            FileMetadataId = metadataId,
            FileName = Path.GetFileName(storedName),
            Direction = FileTransferDirection.Download,
        };
        var completed = Capture<FileTransferCompletedEvent>();

        // Act
        var result = await factory.GetHandler(MessageTypeTag.FileTransferRequest).HandleAsync(request,
            TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        // Assert
        result.ErrorMessage.Should().BeNull();
        factory.FileTransferService.GetActiveTransfers().Should().BeEmpty();
        completed.Should().Contain(e => e.FileMetadataId == metadataId);
        factory.MessageSender.Verify(x => x.SendAsync(
            It.Is<FileTransferResponseMessage>(r => r.TransferId == request.TransferId && r.Success),
            roomId, It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Клиентская загрузка начинается в состояние передачи только после одобрения хоста
    /// и завершается снятием transfer'а
    /// </summary>
    [Fact]
    public async Task UploadShouldPublishStartedEventAndReleaseTransferOnClient()
    {
        // Arrange
        var clientId = Guid.NewGuid();
        var roomContext = CreateRoom();
        roomContext.Participants.AddParticipant(new Participant { Id = clientId, Name = "Клиент" });

        var sourcePath = Path.Combine(Path.GetTempPath(), $"источник-{Guid.NewGuid():N}.bin");
        File.WriteAllBytes(sourcePath, new byte[32]);

        var metadataId = Guid.NewGuid();
        var transferId = Guid.NewGuid();
        var metadata = new FileMetadataMessage
        {
            Id = metadataId,
            SenderId = clientId,
            Sender = new ParticipantInfo { Id = clientId, Name = "Клиент" },
            FileName = "файл.bin",
            FileSize = 32,
            FilePath = sourcePath,
            TransferId = transferId,
        };
        roomContext.Messages.AddMessage(metadata);
        factory.FileTransferService.RegisterFileMetadata(metadataId, roomId, metadata.FileName, sourcePath);
        factory.FileTransferService.RegisterTransfer(new TransferInfo
        {
            TransferId = transferId,
            FileMetadataId = metadataId,
            RoomId = roomId,
            SenderId = clientId,
            Direction = FileTransferDirection.Upload,
            FileName = metadata.FileName,
        });

        var request = new FileTransferRequestMessage
        {
            TransferId = transferId,
            RecipientId = clientId,
            SenderId = selfId,
            FileMetadataId = metadataId,
            Direction = FileTransferDirection.Upload,
        };
        var started = Capture<FileTransferStartedEvent>();
        var completed = Capture<FileTransferCompletedEvent>();

        // Act
        var result = await factory.GetHandler(MessageTypeTag.FileTransferRequest).HandleAsync(request,
            TestMessageContext.Create(roomContext, clientId, Guid.NewGuid(), Role.Client));

        // Assert
        result.ErrorMessage.Should().BeNull();
        started.Should().Contain(e => e.FileMetadataId == metadataId && e.FileSize == 32);
        completed.Should().Contain(e => e.FileMetadataId == metadataId);
        factory.FileTransferService.GetActiveTransfers().Should().BeEmpty();
        factory.MessageSender.Verify(x => x.SendAsync(
            It.Is<FileTransferResponseMessage>(r => r.TransferId == transferId && r.Success),
            roomId, It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Once);

        File.Delete(sourcePath);
    }

    /// <summary>
    /// Зарегистрировать комнату и вернуть её контекст
    /// </summary>
    private RoomContext CreateRoom()
    {
        factory.RoomStore.Register(new Room
        {
            Id = roomId,
            Name = "Комната",
            HostParticipant = new ParticipantInfo { Id = selfId, Name = "Хост" },
        });
        var roomContext = factory.RoomFactory.GetOrCreateContext(roomId);
        roomContext.Participants.AddParticipant(new Participant { Id = selfId, Name = "Хост" });
        return roomContext;
    }

    /// <summary>
    /// Подписаться на события шины и вернуть очередь полученных
    /// </summary>
    private ConcurrentQueue<T> Capture<T>()
        where T : BaseEvent
    {
        var queue = new ConcurrentQueue<T>();
        factory.EventBus.Subscribe<T>((e, _) =>
        {
            queue.Enqueue(e);
            return Task.CompletedTask;
        });
        return queue;
    }
}
