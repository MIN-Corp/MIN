using FluentAssertions;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Stores.Contracts.Models;
using MIN.FileTransfer.Messaging;
using MIN.FileTransfer.Services.Contracts.Models;
using MIN.FileTransfer.Services.Contracts.Models.Enums;
using MIN.Tests.Common;
using Moq;
using Xunit;

namespace MIN.FileTransfer.Tests;

/// <summary>
/// Тесты серверных лимитов в обработчике метаданных файлов
/// </summary>
public class FileMetadataHandlerLimitsTests : IDisposable
{
    private readonly TestRoomFactory rooms = new();
    private readonly FileTransferHandlerTestFactory factory = new();
    private readonly Guid roomId = Guid.NewGuid();
    private readonly Guid selfId = Guid.NewGuid();

    /// <inheritdoc />
    public void Dispose() => rooms.Dispose();

    /// <summary>
    /// Файл с нарушением квоты отклоняется хостом без регистрации передачи
    /// </summary>
    [Fact]
    public async Task HostShouldRejectFileWhenQuotaExceeded()
    {
        // Arrange
        var roomContext = CreateHostRoom(limits => limits.MaxFileSizeBytes = 100);
        var quotaError = "Файл превышает максимальный размер";
        factory.FileQuota
            .Setup(x => x.TryCheckFileAllowed(It.IsAny<Guid>(), It.IsAny<long>(), It.IsAny<RoomLimits>(), out quotaError))
            .Returns(false);
        var message = CreateMetadata(senderId: selfId, fileSize: 500);
        var handler = factory.GetHandler(MessageTypeTag.FileMetadata);

        // Act
        var result = await handler.HandleAsync(message, TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.ErrorMessage.Should().Contain("размер");
        roomContext.Messages.GetMessageCount().Should().Be(0);
        factory.FileTransferService.Verify(x => x.RegisterTransfer(It.IsAny<TransferInfo>()), Times.Never);
    }

    /// <summary>
    /// Файл в пределах квот проходит к запросу загрузки
    /// </summary>
    [Fact]
    public async Task HostShouldProceedWhenQuotaAllows()
    {
        // Arrange
        var roomContext = CreateHostRoom(limits => limits.MaxFileSizeBytes = 500);
        var senderId = Guid.NewGuid();
        roomContext.Participants.AddParticipant(new Participant { Id = senderId, Name = "Отправитель" });
        string? quotaError = null;
        factory.FileQuota
            .Setup(x => x.TryCheckFileAllowed(It.IsAny<Guid>(), It.IsAny<long>(), It.IsAny<RoomLimits>(), out quotaError))
            .Returns(true);
        factory.FileTransferService.Setup(x => x.GetActiveTransfers()).Returns([]);
        var message = CreateMetadata(senderId: senderId, fileSize: 200);
        var handler = factory.GetHandler(MessageTypeTag.FileMetadata);

        // Act
        var result = await handler.HandleAsync(message, TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        // Assert
        factory.FileTransferService.Verify(x => x.RegisterTransfer(It.Is<TransferInfo>(t =>
            t.RoomId == roomId && t.SenderId == senderId && t.Direction == FileTransferDirection.Upload)), Times.Once);
        var response = result.Response.Should().BeOfType<FileTransferRequestMessage>().Subject;
        response.Direction.Should().Be(FileTransferDirection.Upload);
    }

    /// <summary>
    /// Клиентская сторона не проверяет квоты — доверяет хосту
    /// </summary>
    [Fact]
    public async Task ClientShouldBypassQuotaChecks()
    {
        // Arrange
        var roomContext = CreateHostRoom(limits => limits.MaxFileSizeBytes = 100);
        var senderId = Guid.NewGuid();
        roomContext.Participants.AddParticipant(new Participant { Id = senderId, Name = "Отправитель" });
        var message = CreateMetadata(senderId: senderId, fileSize: 500);
        var handler = factory.GetHandler(MessageTypeTag.FileMetadata);

        // Act
        var result = await handler.HandleAsync(message, TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Client));

        // Assert
        result.ErrorMessage.Should().BeNull();
        factory.FileQuota.Verify(x => x.TryCheckFileAllowed(It.IsAny<Guid>(), It.IsAny<long>(), It.IsAny<RoomLimits>(), out It.Ref<string?>.IsAny),
            Times.Never);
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
            Id = roomId, Name = "Комната", HostParticipant = new ParticipantInfo { Id = selfId, Name = "Хост" }, Limits = limits,
        });
        var roomContext = factory.RoomFactory.GetOrCreateContext(roomId);
        roomContext.Participants.AddParticipant(new Participant { Id = selfId, Name = "Хост" });
        return roomContext;
    }

    /// <summary>
    /// Создать сообщение метаданных файла
    /// </summary>
    private static FileMetadataMessage CreateMetadata(Guid senderId, long fileSize)
        => new()
        {
            SenderId = senderId,
            Sender = new ParticipantInfo { Id = senderId, Name = "Отправитель" },
            FileName = "файл.bin",
            FileSize = fileSize,
            TransferId = Guid.NewGuid(),
        };
}
