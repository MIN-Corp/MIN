﻿using System.Collections.Concurrent;
 using FluentAssertions;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Events.Contracts.Models;
using MIN.Core.Handlers.Contracts;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Stateless.RoomRelated.Messages;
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
/// Тесты серверных лимитов и хранения файлов в обработчике метаданных
/// </summary>
public class FileMetadataHandlerLimitsTests : IDisposable
{
    private readonly FileTransferHandlerTestFactory factory = new();
    private readonly Guid roomId = Guid.NewGuid();
    private readonly Guid selfId = Guid.NewGuid();

    /// <inheritdoc />
    public void Dispose() => factory.Dispose();

    /// <summary>
    /// Файл с нарушением лимита размера отклоняется хостом без регистрации передачи
    /// </summary>
    [Fact]
    public async Task HostShouldRejectFileWhenOverSizeLimit()
    {
        // Arrange
        var roomContext = CreateHostRoom(limits => limits.MaxFileSizeBytes = 5);
        var senderId = Guid.NewGuid();
        var senderConnectionId = RegisterClientSender(roomContext, senderId);
        var message = CreateMetadata(senderId: senderId, fileSize: 500, filePath: CreateSourceFile());

        // Act
        var result = await Handler().HandleAsync(message,
            TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.ErrorMessage.Should().Contain("размер");
        roomContext.Messages.GetMessageCount().Should().Be(0);
        factory.FileTransferService.GetActiveTransfers().Should().BeEmpty();
        VerifyTargetedDelete(senderConnectionId, message.Id, Times.Once());
    }

    /// <summary>
    /// Проверка одновременных передач выполняется до квоты
    /// </summary>
    [Fact]
    public async Task HostShouldCheckTransfersBeforeQuota()
    {
        // Arrange — нарушены оба лимита, ожидаем ошибку именно по передачам
        var roomContext = CreateHostRoom(limits =>
        {
            limits.MaxFileSizeBytes = 5;
            limits.MaxActiveTransfers = 1;
        });
        factory.FileTransferService.RegisterTransfer(new TransferInfo
        {
            TransferId = Guid.NewGuid(),
            RoomId = roomId,
            SenderId = Guid.NewGuid(),
            Direction = FileTransferDirection.Download,
            FileName = "занятый.bin",
        });
        var message = CreateMetadata(senderId: selfId, fileSize: 500, filePath: CreateSourceFile());

        // Act
        var result = await Handler().HandleAsync(message,
            TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        // Assert
        result.ErrorMessage.Should().Contain("одновременных передач");
    }

    /// <summary>
    /// Файл в пределах лимитов проходит к запросу загрузки
    /// </summary>
    [Fact]
    public async Task HostShouldProceedWhenLimitsAllow()
    {
        // Arrange
        var roomContext = CreateHostRoom(limits => limits.MaxFileSizeBytes = 500);
        var senderId = Guid.NewGuid();
        var senderConnectionId = RegisterClientSender(roomContext, senderId);
        var sourcePath = CreateSourceFile();
        var message = CreateMetadata(senderId: senderId, fileSize: 200, filePath: sourcePath);

        // Act
        var result = await Handler().HandleAsync(message,
            TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        // Assert
        result.ErrorMessage.Should().BeNull();
        factory.FileTransferService.GetActiveTransfers().Should().ContainSingle(x =>
            x.RoomId == roomId && x.SenderId == senderId && x.Direction == FileTransferDirection.Upload);
        var response = result.Response.Should().BeOfType<FileTransferRequestMessage>().Subject;
        response.Direction.Should().Be(FileTransferDirection.Upload);
        VerifyTargetedDelete(senderConnectionId, message.Id, Times.Never());
    }

    /// <summary>
    /// Клиентская сторона не проверяет лимиты — доверяет хосту
    /// </summary>
    [Fact]
    public async Task ClientShouldBypassLimitChecks()
    {
        // Arrange
        var roomContext = CreateHostRoom(limits =>
        {
            limits.MaxFileSizeBytes = 5;
            limits.MaxActiveTransfers = 1;
        });
        var senderId = Guid.NewGuid();
        roomContext.Participants.AddParticipant(new Participant { Id = senderId, Name = "Отправитель" });
        var message = CreateMetadata(senderId: senderId, fileSize: 500, filePath: CreateSourceFile());

        // Act
        var result = await Handler().HandleAsync(message,
            TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Client));

        // Assert
        result.ErrorMessage.Should().BeNull();
        roomContext.Messages.GetMessageById(message.Id).Should().NotBeNull();
    }

    /// <summary>
    /// Хост сохраняет свой файл в хранилище комнаты и публикует события передачи
    /// </summary>
    [Fact]
    public async Task HostSelfSendShouldStoreFileAndPublishTransferEvents()
    {
        // Arrange
        var roomContext = CreateHostRoom();
        var sourcePath = CreateSourceFile();
        var message = CreateMetadata(senderId: selfId, fileSize: 100, filePath: sourcePath);
        var completed = Capture<FileTransferCompletedEvent>();

        // Act
        var result = await Handler().HandleAsync(message,
            TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        // Assert
        result.ErrorMessage.Should().BeNull();
        roomContext.Messages.GetMessageById(message.Id).Should().NotBeNull();
        factory.FileTransferService.TryGetFileMetadata(message.Id, out var info).Should().BeTrue();
        info.IsStoredOnServer.Should().BeTrue();
        info.OriginalPath.Should().BeNull();
        File.Exists(message.FilePath).Should().BeTrue();
        message.AsDownloaded.Should().BeTrue();
        completed.Should().Contain(e => e.FileMetadataId == message.Id && e.FilePath == message.FilePath);
    }

    /// <summary>
    /// Хостовое сообщение попадает в историю: без этого его удаление не находит сообщение
    /// </summary>
    [Fact]
    public async Task HostSelfSendShouldBeDeletableFromStore()
    {
        // Arrange
        var roomContext = CreateHostRoom();
        var message = CreateMetadata(senderId: selfId, fileSize: 100, filePath: CreateSourceFile());
        await Handler().HandleAsync(message,
            TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        // Act
        roomContext.Messages.RemoveMessage(message.Id);

        // Assert
        roomContext.Messages.GetMessageById(message.Id).Should().BeNull();
    }

    /// <summary>
    /// Ошибка сохранения файла хостом уходит отправителю как ошибка передачи
    /// </summary>
    [Fact]
    public async Task HostSelfSendShouldFailWhenStorageBroken()
    {
        // Arrange
        var roomContext = CreateHostRoom();
        var message = CreateMetadata(senderId: selfId, fileSize: 100,
            filePath: Path.Combine(Path.GetTempPath(), $"нет-такого-файла-{Guid.NewGuid():N}.bin"));
        var failed = Capture<FileTransferFailedEvent>();

        // Act
        var result = await Handler().HandleAsync(message,
            TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        // Assert
        result.ErrorMessage.Should().Contain("хранилище");
        roomContext.Messages.GetMessageById(message.Id).Should().BeNull();
        failed.Should().Contain(e => e.FileMetadataId == message.Id && e.SenderId == selfId);
    }

    /// <summary>
    /// Отклонённое предложение клиента удаляется у отправителя адресным MessageDeleteMessage
    /// </summary>
    [Fact]
    public async Task HostShouldSendTargetedDeleteToSenderOnRejection()
    {
        // Arrange
        var roomContext = CreateHostRoom(limits => limits.MaxFileSizeBytes = 5);
        var senderId = Guid.NewGuid();
        var senderConnectionId = RegisterClientSender(roomContext, senderId);
        var message = CreateMetadata(senderId: senderId, fileSize: 500, filePath: CreateSourceFile());

        // Act
        await Handler().HandleAsync(message,
            TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        // Assert
        VerifyTargetedDelete(senderConnectionId, message.Id, Times.Once());
    }

    /// <summary>
    /// Зарегистрировать комнату с хостом и вернуть её контекст
    /// </summary>
    private RoomContext CreateHostRoom(Action<RoomLimits>? setupLimits = null)
    {
        var limits = new RoomLimits();
        setupLimits?.Invoke(limits);

        factory.RoomStore.Register(new Room
        {
            Id = roomId,
            Name = "Комната",
            HostParticipant = new ParticipantInfo { Id = selfId, Name = "Хост" },
            Limits = limits,
        });
        var roomContext = factory.RoomFactory.GetOrCreateContext(roomId);
        roomContext.Participants.AddParticipant(new Participant { Id = selfId, Name = "Хост" });
        return roomContext;
    }

    /// <summary>
    /// Зарегистрировать клиента-отправителя и вернуть идентификатор его соединения
    /// </summary>
    private Guid RegisterClientSender(RoomContext roomContext, Guid? senderId = null)
    {
        var id = senderId ?? Guid.NewGuid();
        var connectionId = Guid.NewGuid();
        roomContext.Participants.AddParticipant(new Participant { Id = id, Name = "Отправитель" });
        roomContext.Connections.Register(connectionId, new ParticipantInfo { Id = id, Name = "Отправитель" });
        return connectionId;
    }

    /// <summary>
    /// Создать сообщение метаданных файла
    /// </summary>
    private static FileMetadataMessage CreateMetadata(Guid senderId, long fileSize, string filePath)
        => new()
        {
            SenderId = senderId,
            Sender = new ParticipantInfo { Id = senderId, Name = "Отправитель" },
            FileName = "файл.png",
            FileSize = fileSize,
            FilePath = filePath,
            TransferId = Guid.NewGuid(),
        };

    /// <summary>
    /// Создать временный файл-источник
    /// </summary>
    private static string CreateSourceFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"источник-{Guid.NewGuid():N}.bin");
        File.WriteAllBytes(path, new byte[10]);
        return path;
    }

    /// <summary>
    /// Обработчик метаданных из фабрики
    /// </summary>
    private IMessageHandler Handler() => factory.GetHandler(MessageTypeTag.FileMetadata);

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

    /// <summary>
    /// Проверить адресную отправку MessageDeleteMessage отправителю
    /// </summary>
    private void VerifyTargetedDelete(Guid senderConnectionId, Guid fileMetadataId, Times times)
        => factory.MessageSender.Verify(x => x.SendAsync(
            It.Is<MessageDeleteMessage>(m => m.MessageIdToDelete == fileMetadataId),
            roomId, senderConnectionId, It.IsAny<CancellationToken>()), times);
}
