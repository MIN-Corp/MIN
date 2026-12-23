﻿using FluentAssertions;
using FluentAssertions.Execution;
using MIN.Core.Cryptography.Contracts.Interfaces;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Protocol.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Interfaces.Lifecycle;
using MIN.Core.Services.Contracts.Interfaces.Messaging;
using MIN.Core.Services.Contracts.Interfaces.Moderation;
using MIN.Core.Services.Contracts.Interfaces.Persistence;
using MIN.Core.Services.Lifecycle;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Registries.Interfaces;
using MIN.Core.Transport.Contracts.Interfaces;
using MIN.Core.Transport.Contracts.Models;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Tests.Common;
using Moq;
using Xunit;

namespace MIN.Core.Services.Tests.Lifecycle;

/// <summary>
/// Тесты жизненного цикла хостинга: откат при отмене и сохранении настроек сети
/// </summary>
public class HostRoomServiceTests
{
    private readonly Mock<ITransport> transport = new();
    private readonly Mock<IRoomConnectionRegistry> registry = new();
    private readonly Mock<IRoomStore> roomStore = new();
    private readonly Mock<IRoomPersistenceService> persistence = new();
    private readonly Guid roomId = Guid.NewGuid();
    private readonly Guid hostConnectionId = Guid.NewGuid();
    private readonly IRoomLifecycleManager manager;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="HostRoomServiceTests"/>
    /// </summary>
    public HostRoomServiceTests()
    {
        var identity = new TestIdentityService
        {
            SelfParticipant = new Participant { Name = "Автор" },
        };

        manager = new RoomLifecycleManager(
            transport.Object,
            new Mock<IClientHandshake>().Object,
            new Mock<IHostHandshake>().Object,
            roomStore.Object,
            new Mock<IRoomFactory>().Object,
            new Mock<IMessageSender>().Object,
            new Mock<IMessageRouter>().Object,
            identity,
            new Mock<IMessageEncryptor>().Object,
            new Mock<IPasswordHasher>().Object,
            registry.Object,
            new Mock<IVersionProvider>().Object,
            new Mock<IEventBus>().Object,
            new Mock<ISlowModeService>().Object,
            new Mock<IJoinFloodService>().Object,
            persistence.Object,
            Mock.Of<ILoggerProvider>());
    }

    /// <summary>
    /// Отмена во время настройки эндпоинтов останавливает уже запущенный транспорт
    /// </summary>
    [Fact]
    public async Task StartHostingAsyncShouldStopTransportWhenEndpointSetupCancelled()
    {
        // Arrange
        transport.Setup(t => t.StartHostingAsync(
                It.IsAny<Guid?>(), It.IsAny<ushort?>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(hostConnectionId);

        transport.Setup(t => t.SetUpEndpoints(
                It.IsAny<Guid>(), It.IsAny<NetworkOptions>(), It.IsAny<NetworkOptions?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());

        var roomInfo = new RoomInfo { Name = "Тест" };

        // Act
        var act = () => manager.StartHostingAsync(roomInfo, new NetworkOptions(), null, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();

        transport.Verify(t => t.StopHostingAsync(hostConnectionId), Times.Once);
    }

    /// <summary>
    /// Настройки сети сохраняются, даже если комната сейчас не хостится
    /// </summary>
    [Fact]
    public async Task UpdateNetworkOptionsShouldSaveOptionsWhenNotHosting()
    {
        // Arrange — TryGetServerConnectionIdByRoomId возвращает false по умолчанию
        var room = new Room(new RoomInfo { Name = "Тест" })
        {
            ConnectionAddresses = [],
        };
        roomStore.Setup(s => s.GetRoom(roomId)).Returns(room);

        // Act
        var endpoints = await manager.UpdateNetworkOptions(
            roomId, new NetworkOptions { PrefferredPort = 6000 }, CancellationToken.None);

        // Assert
        using (new AssertionScope())
        {
            room.LocalRoomSettings.NetworkOptions.PrefferredPort.Should().Be(6000);
            persistence.Verify(p => p.MarkDirty(roomId), Times.Once);
            transport.Verify(t => t.SetUpEndpoints(
                It.IsAny<Guid>(), It.IsAny<NetworkOptions>(), It.IsAny<NetworkOptions?>(),
                It.IsAny<CancellationToken>()), Times.Never);
            endpoints.Should().BeSameAs(room.ConnectionAddresses);
        }
    }

    /// <summary>
    /// При активном хостинге настройки сети обновляются через транспорт
    /// </summary>
    [Fact]
    public async Task UpdateNetworkOptionsShouldUpdateViaTransportWhenHosting()
    {
        // Arrange
        var room = new Room(new RoomInfo { Name = "Тест" })
        {
            ConnectionAddresses = [],
        };
        roomStore.Setup(s => s.GetRoom(roomId)).Returns(room);
        registry.Setup(r => r.TryGetServerConnectionIdByRoomId(roomId, out It.Ref<Guid>.IsAny))
            .Returns(true);

        var transportedEndpoints = new List<IEndpoint> { new Mock<IEndpoint>().Object };
        transport.Setup(t => t.SetUpEndpoints(
                It.IsAny<Guid>(), It.IsAny<NetworkOptions>(), It.IsAny<NetworkOptions?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(transportedEndpoints);

        // Act
        var endpoints = await manager.UpdateNetworkOptions(
            roomId, new NetworkOptions { PrefferredPort = 6000 }, CancellationToken.None);

        // Assert
        using (new AssertionScope())
        {
            room.LocalRoomSettings.NetworkOptions.PrefferredPort.Should().Be(6000);
            persistence.Verify(p => p.MarkDirty(roomId), Times.Once);
            transport.Verify(t => t.SetUpEndpoints(
                It.IsAny<Guid>(), It.IsAny<NetworkOptions>(), It.IsAny<NetworkOptions?>(),
                It.IsAny<CancellationToken>()), Times.Once);
            endpoints.Should().BeSameAs(room.ConnectionAddresses);
            room.ConnectionAddresses.Should().Contain(transportedEndpoints[0]);
        }
    }
}
