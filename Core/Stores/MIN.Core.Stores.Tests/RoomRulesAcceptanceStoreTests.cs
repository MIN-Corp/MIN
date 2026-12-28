using FluentAssertions;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Services;
using MIN.Tests.Common;
using Xunit;

namespace MIN.Core.Stores.Tests;

/// <summary>
/// Тесты на <see cref="RoomRulesAcceptanceStore"/>
/// </summary>
public class RoomRulesAcceptanceStoreTests
{
    /// <summary>
    /// Принятые правила сохраняются и читаются новым экземпляром хранилища
    /// </summary>
    [Fact]
    public void AcceptShouldPersistBetweenInstances()
    {
        // Arrange
        using var appData = new TestAppDataProvider();
        var roomId = Guid.NewGuid();
        var hash = IRoomRulesAcceptanceStore.ComputeHash("Не спамить");
        IRoomRulesAcceptanceStore store = new RoomRulesAcceptanceStore(appData, new TestLoggerProvider());

        // Act
        store.Accept(roomId, hash);
        IRoomRulesAcceptanceStore reloaded = new RoomRulesAcceptanceStore(appData, new TestLoggerProvider());

        // Assert
        reloaded.IsAccepted(roomId, hash).Should().BeTrue();
    }

    /// <summary>
    /// Неизвестная комната или другой хэш правил считаются непринятыми
    /// </summary>
    [Fact]
    public void IsAcceptedShouldReturnFalseForUnknownRoomOrHash()
    {
        // Arrange
        using var appData = new TestAppDataProvider();
        var roomId = Guid.NewGuid();
        IRoomRulesAcceptanceStore store = new RoomRulesAcceptanceStore(appData, new TestLoggerProvider());
        store.Accept(roomId, IRoomRulesAcceptanceStore.ComputeHash("Правила v1"));

        // Act
        var otherRoom = store.IsAccepted(Guid.NewGuid(), IRoomRulesAcceptanceStore.ComputeHash("Правила v1"));
        var otherHash = store.IsAccepted(roomId, IRoomRulesAcceptanceStore.ComputeHash("Правила v2"));

        // Assert
        otherRoom.Should().BeFalse();
        otherHash.Should().BeFalse();
    }

    /// <summary>
    /// Повторное принятие затирает запись о прежней версии правил этой же комнаты
    /// </summary>
    [Fact]
    public void AcceptShouldReplacePreviousRulesOfSameRoom()
    {
        // Arrange
        using var appData = new TestAppDataProvider();
        var roomId = Guid.NewGuid();
        var oldHash = IRoomRulesAcceptanceStore.ComputeHash("Старые правила");
        var newHash = IRoomRulesAcceptanceStore.ComputeHash("Новые правила");
        IRoomRulesAcceptanceStore store = new RoomRulesAcceptanceStore(appData, new TestLoggerProvider());

        // Act
        store.Accept(roomId, oldHash);
        store.Accept(roomId, newHash);

        // Assert
        store.IsAccepted(roomId, oldHash).Should().BeFalse();
        store.IsAccepted(roomId, newHash).Should().BeTrue();
        store.IsAccepted(Guid.NewGuid(), newHash).Should().BeFalse();
    }
}
