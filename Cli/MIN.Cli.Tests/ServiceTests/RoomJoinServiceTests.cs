using FluentAssertions;
using MIN.Cli.Infrastructure.Services;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Events;
using MIN.Core.Events.Services;
using MIN.Core.Handlers.Contracts.Constants;
using MIN.Core.Services.Contracts.Exceptions;
using MIN.Core.Services.Contracts.Interfaces.Lifecycle;
using MIN.Core.Services.Contracts.Models;
using MIN.Core.Transport.Contracts.Interfaces;
using MIN.Core.Transport.TcpSockets.Models;
using MIN.Tests.Common;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.ServiceTests;

/// <summary>
/// Тесты <see cref="RoomJoinService"/>
/// </summary>
public class RoomJoinServiceTests
{
    private readonly TestLoggerProvider logger = new();
    private readonly IEventBus bus;
    private readonly Mock<IRoomLifecycleManager> lifecycle = new();

    /// <summary>
    /// Создать окружение теста
    /// </summary>
    public RoomJoinServiceTests()
    {
        bus = new InMemoryEventBus(logger);
    }

    private RoomJoinService CreateService() =>
        new(lifecycle.Object, bus, TimeSpan.FromMilliseconds(200));

    private static Room RoomWithId(Guid roomId) =>
        new(new RoomInfo { Id = roomId, Name = "cli" });

    /// <summary>
    /// Подключение должно завершаться по событию состояния комнаты
    /// </summary>
    [Fact]
    public async Task JoinShouldReturnRoomOnStateChangedEvent()
    {
        var roomId = Guid.NewGuid();
        lifecycle.Setup(s => s.ConnectAsync(It.IsAny<IEndpoint>(), It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ConnectionResult(roomId, Guid.NewGuid()));
        var service = CreateService();

        var joinTask = service.JoinAsync(new TcpEndpoint(), roomId, null, CancellationToken.None);

        await bus.PublishAsync(new RoomStateChangedEvent { Room = RoomWithId(roomId) });
        var outcome = await joinTask;

        outcome.Room.Should().NotBeNull();
        outcome.Room!.Name.Should().Be("cli");
        outcome.PasswordRejected.Should().BeFalse();
        outcome.ErrorMessage.Should().BeNull();
    }

    /// <summary>
    /// Ошибка неверного пароля должна помечаться как отклонение пароля
    /// </summary>
    [Fact]
    public async Task JoinShouldReportPasswordRejected()
    {
        var roomId = Guid.NewGuid();
        lifecycle.Setup(s => s.ConnectAsync(It.IsAny<IEndpoint>(), It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ConnectionResult(roomId, Guid.NewGuid()));
        var service = CreateService();

        var joinTask = service.JoinAsync(new TcpEndpoint(), roomId, "неверный", CancellationToken.None);

        await bus.PublishAsync(new ErrorOccurredEvent
        {
            RoomId = roomId,
            NeedToDisconnect = true,
            ErrorMessage = RoomPasswordConstants.WrongPasswordMessage,
        });
        var outcome = await joinTask;

        outcome.Room.Should().BeNull();
        outcome.PasswordRejected.Should().BeTrue();
    }

    /// <summary>
    /// Ошибка с NeedToDestroy должна уничтожать комнату и отключаться
    /// </summary>
    [Fact]
    public async Task JoinShouldDestroyRoomOnNeedToDestroyError()
    {
        var roomId = Guid.NewGuid();
        var connectionId = Guid.NewGuid();
        lifecycle.Setup(s => s.ConnectAsync(It.IsAny<IEndpoint>(), It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ConnectionResult(roomId, connectionId));
        var service = CreateService();

        var joinTask = service.JoinAsync(new TcpEndpoint(), roomId, null, CancellationToken.None);

        await bus.PublishAsync(new ErrorOccurredEvent { RoomId = roomId, NeedToDestroy = true, ErrorMessage = "регистрация отклонена" });
        await joinTask;

        lifecycle.Verify(s => s.MarkRoomForDeletion(roomId), Times.Once);
        lifecycle.Verify(s => s.DisconnectAsync(roomId, connectionId), Times.Once);
    }

    /// <summary>
    /// События чужих комнат должны игнорироваться
    /// </summary>
    [Fact]
    public async Task JoinShouldIgnoreEventsFromOtherRooms()
    {
        var roomId = Guid.NewGuid();
        lifecycle.Setup(s => s.ConnectAsync(It.IsAny<IEndpoint>(), It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ConnectionResult(roomId, Guid.NewGuid()));
        var service = CreateService();

        var joinTask = service.JoinAsync(new TcpEndpoint(), roomId, null, CancellationToken.None);

        await bus.PublishAsync(new RoomStateChangedEvent { Room = RoomWithId(Guid.NewGuid()) });
        var outcome = await joinTask;

        outcome.Room.Should().BeNull();
    }

    /// <summary>
    /// Несовпадение идентификации комнаты должно возвращаться как Mismatch
    /// </summary>
    [Fact]
    public async Task JoinShouldReturnMismatch()
    {
        var actualRoom = new RoomInfo { Id = Guid.NewGuid(), Name = "Другая" };
        lifecycle.Setup(s => s.ConnectAsync(It.IsAny<IEndpoint>(), It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RoomIdentityMismatchException(Guid.NewGuid(), Guid.NewGuid(), false, actualRoom));
        var service = CreateService();

        var outcome = await service.JoinAsync(new TcpEndpoint(), Guid.NewGuid(), null, CancellationToken.None);

        outcome.Room.Should().BeNull();
        outcome.Mismatch.Should().NotBeNull();
        outcome.Mismatch!.ActualRoom.Id.Should().Be(actualRoom.Id);
    }

    /// <summary>
    /// Ошибка транспорта должна возвращаться как сообщение
    /// </summary>
    [Fact]
    public async Task JoinShouldReturnTransportError()
    {
        lifecycle.Setup(s => s.ConnectAsync(It.IsAny<IEndpoint>(), It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("нет сети"));
        var service = CreateService();

        var outcome = await service.JoinAsync(new TcpEndpoint(), null, null, CancellationToken.None);

        outcome.Room.Should().BeNull();
        outcome.ErrorMessage.Should().Contain("нет сети");
    }

    /// <summary>
    /// Отсутствие событий должно приводить к таймауту
    /// </summary>
    [Fact]
    public async Task JoinShouldTimeoutWhenNoEventsArrive()
    {
        var roomId = Guid.NewGuid();
        lifecycle.Setup(s => s.ConnectAsync(It.IsAny<IEndpoint>(), It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ConnectionResult(roomId, Guid.NewGuid()));
        var service = CreateService();

        var outcome = await service.JoinAsync(new TcpEndpoint(), roomId, null, CancellationToken.None);

        outcome.Room.Should().BeNull();
        outcome.ErrorMessage.Should().NotBeNull();
    }
}
