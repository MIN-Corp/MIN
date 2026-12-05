using FluentAssertions;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Stateless.RoomRelated.Join;
using MIN.Tests.Common;
using Xunit;

namespace MIN.Core.Handlers.Tests;

/// <summary>
/// Тесты лимита попыток подключения в обработчике входа участников
/// </summary>
public class ParticipantJoinLimitsTests : IDisposable
{
    private readonly HandlerTestFactory factory = new();
    private readonly Guid roomId = Guid.NewGuid();
    private readonly Guid selfId = Guid.NewGuid();

    /// <inheritdoc />
    public void Dispose() => factory.Dispose();

    /// <summary>
    /// Попытки подключения с одного IP сверх лимита отклоняются
    /// </summary>
    [Fact]
    public async Task JoinFloodShouldBeRejectedAfterLimit()
    {
        // Arrange
        factory.RoomStore.Register(new Room
        {
            Id = roomId,
            Name = "Комната",
            HostParticipant = new ParticipantInfo { Id = selfId, Name = "Хост" },
            MaximumParticipants = 10,
            Limits = new RoomLimits { MaxJoinsPerMinute = 2 },
        });
        var roomContext = factory.RoomFactory.GetOrCreateContext(roomId);
        var connectionId = Guid.NewGuid();
        roomContext.Connections.RegisterConnectionIp(connectionId, "10.0.0.1");
        var handler = factory.GetHandler(MessageTypeTag.RoomJoinRequest);
        var context = TestMessageContext.Create(roomContext, selfId, connectionId, Role.Host);

        // Act
        var first = await handler.HandleAsync(new RoomJoinRequestMessage { SenderId = Guid.NewGuid() }, context);
        var second = await handler.HandleAsync(new RoomJoinRequestMessage { SenderId = Guid.NewGuid() }, context);
        var third = await handler.HandleAsync(new RoomJoinRequestMessage { SenderId = Guid.NewGuid() }, context);

        // Assert
        first.Response.Should().BeOfType<RoomJoinResponseMessage>();
        second.Response.Should().BeOfType<RoomJoinResponseMessage>();
        third.IsSuccess.Should().BeTrue();
        third.ErrorMessage.Should().Contain("Слишком много попыток");
        third.Response.Should().BeNull();
    }

    /// <summary>
    /// Попытки с разных IP не влияют на лимиты друг друга
    /// </summary>
    [Fact]
    public async Task JoinFloodShouldTrackIpsIndependently()
    {
        // Arrange
        factory.RoomStore.Register(new Room
        {
            Id = roomId,
            Name = "Комната",
            HostParticipant = new ParticipantInfo { Id = selfId, Name = "Хост" },
            MaximumParticipants = 10,
            Limits = new RoomLimits { MaxJoinsPerMinute = 1 },
        });
        var roomContext = factory.RoomFactory.GetOrCreateContext(roomId);
        var firstConnectionId = Guid.NewGuid();
        var secondConnectionId = Guid.NewGuid();
        roomContext.Connections.RegisterConnectionIp(firstConnectionId, "10.0.0.1");
        roomContext.Connections.RegisterConnectionIp(secondConnectionId, "10.0.0.2");
        var handler = factory.GetHandler(MessageTypeTag.RoomJoinRequest);

        // Act
        var firstIpFirst = await handler.HandleAsync(new RoomJoinRequestMessage { SenderId = Guid.NewGuid() },
            TestMessageContext.Create(roomContext, selfId, firstConnectionId, Role.Host));
        var secondIpFirst = await handler.HandleAsync(new RoomJoinRequestMessage { SenderId = Guid.NewGuid() },
            TestMessageContext.Create(roomContext, selfId, secondConnectionId, Role.Host));

        // Assert
        firstIpFirst.Response.Should().BeOfType<RoomJoinResponseMessage>();
        secondIpFirst.Response.Should().BeOfType<RoomJoinResponseMessage>();
    }

    /// <summary>
    /// При отключённом лимите подключения не ограничиваются
    /// </summary>
    [Fact]
    public async Task JoinFloodShouldAllowWithDisabledLimit()
    {
        // Arrange
        factory.RoomStore.Register(new Room
        {
            Id = roomId,
            Name = "Комната",
            HostParticipant = new ParticipantInfo { Id = selfId, Name = "Хост" },
            MaximumParticipants = 10,
            Limits = new RoomLimits { MaxJoinsPerMinute = 0 },
        });
        var roomContext = factory.RoomFactory.GetOrCreateContext(roomId);
        var connectionId = Guid.NewGuid();
        roomContext.Connections.RegisterConnectionIp(connectionId, "10.0.0.1");
        var handler = factory.GetHandler(MessageTypeTag.RoomJoinRequest);
        var context = TestMessageContext.Create(roomContext, selfId, connectionId, Role.Host);

        // Act
        await handler.HandleAsync(new RoomJoinRequestMessage { SenderId = Guid.NewGuid() }, context);
        await handler.HandleAsync(new RoomJoinRequestMessage { SenderId = Guid.NewGuid() }, context);
        var third = await handler.HandleAsync(new RoomJoinRequestMessage { SenderId = Guid.NewGuid() }, context);

        // Assert
        third.Response.Should().BeOfType<RoomJoinResponseMessage>();
        third.ErrorMessage.Should().BeNull();
    }
}
