using FluentAssertions;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Stores.Contracts.Models;
using MIN.Sessions.Core.Messaging.OutOfSubRoom;
using MIN.Sessions.Core.Services.Contracts.Enums;
using MIN.Sessions.Core.Services.Contracts.Interfaces;
using MIN.Sessions.Core.Services.Contracts.Models;
using MIN.Sessions.Core.Transport.Contracts.Models;
using MIN.Tests.Common;
using Moq;
using Xunit;

namespace MIN.Sessions.Core.Tests;

/// <summary>
/// Тесты лимита активных сессий в обработчике хостинга сессий
/// </summary>
public class SessionHostHandlerLimitsTests
{
    private readonly TestRoomFactory rooms = new();
    private readonly SessionHandlerTestFactory factory = new();
    private readonly Guid roomId = Guid.NewGuid();
    private readonly Guid selfId = Guid.NewGuid();

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="SessionHostHandlerLimitsTests"/>
    /// </summary>
    public SessionHostHandlerLimitsTests()
    {
        factory.SessionScanner.Setup(x => x.GetSessionById(It.IsAny<string>())).Returns(new Session
        {
            SessionId = "сессия",
            Name = "Сессия",
            Version = new Version(1, 0, 0, 0),
            Kind = SessionKind.Process,
        });
    }

    /// <summary>
    /// Достигнутый лимит активных сессий отклоняет запуск новой
    /// </summary>
    [Fact]
    public async Task HostShouldRejectSessionWhenLimitExceeded()
    {
        // Arrange
        var roomContext = CreateHostRoom(limits => limits.MaxActiveSessions = 1);
        factory.InstanceManager.Setup(x => x.GetServerInstancesCount(roomId)).Returns(1);
        var handler = factory.GetHandler(MessageTypeTag.SessionHostRequest);

        // Act
        var result = await handler.HandleAsync(CreateRequest(), TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.ErrorMessage.Should().Contain("лимит активных сессий");
        factory.InstanceManager.Verify(x => x.StartAsync(It.IsAny<Session>(), It.IsAny<SessionInstanceContext>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// До лимита сессия запускается
    /// </summary>
    [Fact]
    public async Task HostShouldStartSessionWhenUnderLimit()
    {
        // Arrange
        var roomContext = CreateHostRoom(limits => limits.MaxActiveSessions = 1);
        factory.InstanceManager.Setup(x => x.GetServerInstancesCount(roomId)).Returns(0);
        factory.InstanceManager
            .Setup(x => x.StartAsync(It.IsAny<Session>(), It.IsAny<SessionInstanceContext>(), It.IsAny<CancellationToken>()))
            .Returns(Task.FromResult<ISessionInstance?>(null));
        var handler = factory.GetHandler(MessageTypeTag.SessionHostRequest);

        // Act
        await handler.HandleAsync(CreateRequest(), TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        // Assert
        factory.InstanceManager.Verify(x => x.StartAsync(It.IsAny<Session>(), It.IsAny<SessionInstanceContext>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Отключённый лимит (0) не мешает запуску сессий
    /// </summary>
    [Fact]
    public async Task HostShouldStartSessionsWithDisabledLimit()
    {
        // Arrange
        var roomContext = CreateHostRoom(limits => limits.MaxActiveSessions = 0);
        var handler = factory.GetHandler(MessageTypeTag.SessionHostRequest);

        // Act
        await handler.HandleAsync(CreateRequest(), TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        // Assert
        factory.InstanceManager.Verify(x => x.StartAsync(It.IsAny<Session>(), It.IsAny<SessionInstanceContext>(), It.IsAny<CancellationToken>()), Times.Once);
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
        var roomContext = rooms.Factory.GetOrCreateContext(roomId);
        roomContext.Participants.AddParticipant(new Participant { Id = selfId, Name = "Хост" });
        return roomContext;
    }

    /// <summary>
    /// Создать запрос на хостинг сессии
    /// </summary>
    private SessionHostRequestMessage CreateRequest()
        => new()
        {
            SenderId = selfId,
            SessionId = "сессия",
            SessionVersion = new Version(1, 0, 0, 0),
            SubRoomId = null,
        };
}
