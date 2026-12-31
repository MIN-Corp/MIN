using FluentAssertions;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Events.Events;
using MIN.Core.Handlers.Contracts.Models;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Stateless.RoomRelated.Admin;
using MIN.Tests.Common;
using Moq;
using Xunit;

namespace MIN.Core.Handlers.Tests;

/// <summary>
/// Тесты обработчика удалённых команд администратора
/// </summary>
public class AdminCommandHandlerTests : IDisposable
{
    private readonly HandlerTestFactory factory = new();
    private readonly Guid roomId = Guid.NewGuid();
    private readonly Guid hostId = Guid.NewGuid();
    private readonly Guid adminId = Guid.NewGuid();
    private readonly Guid memberId = Guid.NewGuid();
    private readonly Guid connectionId = Guid.NewGuid();

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="AdminCommandHandlerTests"/>
    /// </summary>
    public AdminCommandHandlerTests()
    {
        var room = new Room
        {
            Id = roomId,
            Name = "Комната",
            HostParticipant = new ParticipantInfo { Id = hostId, Name = "Хост" },
        };
        factory.RoomStore.Register(room);

        var context = factory.RoomFactory.GetOrCreateContext(roomId);
        context.Participants.AddParticipant(new Participant(new ParticipantInfo { Id = adminId, Name = "Админ" }));
        context.Participants.AddParticipant(new Participant(new ParticipantInfo { Id = memberId, Name = "Юзер" }));
        context.Connections.Register(connectionId, new ParticipantInfo { Id = adminId, Name = "Админ" });
        room.LocalRoomSettings.ParticipantRoles[adminId] = ParticipantRole.Admin;
    }

    private MessageContext CreateContext(Role role, Guid? connection = null)
        => TestMessageContext.Create(factory.RoomFactory.GetOrCreateContext(roomId), hostId, connection ?? connectionId, role);

    private AdminCommandMessage CreateCommand(string command, Guid senderId)
        => new() { Command = command, SenderId = senderId, RecipientId = hostId };

    /// <summary>
    /// Администратор выполняет команду из белого списка
    /// </summary>
    [Fact]
    public async Task AdminCommandShouldExecuteAndReturnOutput()
    {
        // Arrange
        factory.RemoteExecutor
            .Setup(e => e.ExecuteAsync("kick Bob", roomId, It.IsAny<CancellationToken>()))
            .ReturnsAsync("Кикнут Bob");
        var handler = factory.GetHandler(MessageTypeTag.AdminCommand);

        // Act
        var result = await handler.HandleAsync(CreateCommand("kick Bob", adminId), CreateContext(Role.Host));

        // Assert
        result.IsSuccess.Should().BeTrue();
        var response = result.Response.Should().BeOfType<AdminCommandResponseMessage>().Subject;
        response.Command.Should().Be("kick Bob");
        response.Output.Should().Be("Кикнут Bob");
        response.IsSuccess.Should().BeTrue();
        response.RecipientId.Should().Be(adminId);
    }

    /// <summary>
    /// Не администратор получает отказ
    /// </summary>
    [Fact]
    public async Task NonAdminCommandShouldBeDenied()
    {
        // Arrange
        var memberConnection = Guid.NewGuid();
        factory.RoomFactory.GetOrCreateContext(roomId).Connections.Register(memberConnection,
            new ParticipantInfo { Id = memberId, Name = "Юзер" });
        var handler = factory.GetHandler(MessageTypeTag.AdminCommand);

        // Act
        var result = await handler.HandleAsync(CreateCommand("kick Bob", memberId), CreateContext(Role.Host, memberConnection));

        // Assert
        var response = result.Response.Should().BeOfType<AdminCommandResponseMessage>().Subject;
        response.IsSuccess.Should().BeFalse();
        response.Output.Should().Contain("Недостаточно прав");
    }

    /// <summary>
    /// Команда вне белого списка отклоняется
    /// </summary>
    [Fact]
    public async Task NonWhitelistedCommandShouldBeDenied()
    {
        // Arrange
        var handler = factory.GetHandler(MessageTypeTag.AdminCommand);

        // Act
        var result = await handler.HandleAsync(CreateCommand("exit", adminId), CreateContext(Role.Host));

        // Assert
        var response = result.Response.Should().BeOfType<AdminCommandResponseMessage>().Subject;
        response.IsSuccess.Should().BeFalse();
        response.Output.Should().Contain("недоступна удалённо");
        factory.RemoteExecutor.Verify(
            e => e.ExecuteAsync(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>
    /// Команда от неизвестного соединения отбрасывается
    /// </summary>
    [Fact]
    public async Task UnknownConnectionShouldBeDropped()
    {
        // Arrange
        var unknownConnection = Guid.NewGuid();
        var handler = factory.GetHandler(MessageTypeTag.AdminCommand);

        // Act
        var result = await handler.HandleAsync(CreateCommand("kick Bob", adminId), CreateContext(Role.Host, unknownConnection));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Response.Should().BeNull();
    }

    /// <summary>
    /// Клиент не обрабатывает команду администратора
    /// </summary>
    [Fact]
    public async Task AdminCommandOnClientShouldBeIgnored()
    {
        // Arrange
        var handler = factory.GetHandler(MessageTypeTag.AdminCommand);

        // Act
        var result = await handler.HandleAsync(CreateCommand("kick Bob", adminId), CreateContext(Role.Client));

        // Assert
        result.Response.Should().BeNull();
    }

    /// <summary>
    /// Ответ хоста на клиенте публикует событие
    /// </summary>
    [Fact]
    public async Task AdminCommandResponseOnClientShouldPublishEvent()
    {
        // Arrange
        var handler = factory.GetHandler(MessageTypeTag.AdminCommandResponse);
        var response = new AdminCommandResponseMessage
        {
            SenderId = hostId,
            Command = "participants",
            Output = "1. Хост",
            IsSuccess = true,
        };

        // Act
        var result = await handler.HandleAsync(response, CreateContext(Role.Client));

        // Assert
        result.IsSuccess.Should().BeTrue();
        var @event = result.ResultEvent.Should().BeOfType<AdminCommandResponseEvent>().Subject;
        @event.Command.Should().Be("participants");
        @event.Output.Should().Be("1. Хост");
        @event.IsSuccess.Should().BeTrue();
        @event.RoomId.Should().Be(roomId);
    }

    /// <inheritdoc />
    public void Dispose() => factory.Dispose();
}
