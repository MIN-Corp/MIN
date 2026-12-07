﻿using FluentAssertions;
using MIN.Core.Services.Contracts.Interfaces.Moderation;
using MIN.Core.Services.Moderation;
using Xunit;

namespace MIN.Core.Services.Tests.Moderation;

/// <summary>
/// Тесты защиты от флуда подключениями
/// </summary>
public class JoinFloodServiceTests
{
    private readonly IJoinFloodService service = new JoinFloodService();

    /// <summary>
    /// Первая попытка подключения с IP разрешена
    /// </summary>
    [Fact]
    public void TryRegisterShouldAllowFirstAttempt()
    {
        // Act
        var allowed = service.TryRegisterJoinAttempt(Guid.NewGuid(), "10.0.0.1",
            TimeSpan.FromMinutes(1), 5, out var retryAfter);

        // Assert
        allowed.Should().BeTrue();
        retryAfter.Should().Be(TimeSpan.Zero);
    }

    /// <summary>
    /// Попытки сверх лимита блокируются с указанием времени до повтора
    /// </summary>
    [Fact]
    public void TryRegisterShouldBlockAfterMaxAttempts()
    {
        // Arrange
        var roomId = Guid.NewGuid();
        var window = TimeSpan.FromMinutes(1);

        // Act
        service.TryRegisterJoinAttempt(roomId, "10.0.0.1", window, 2, out _);
        service.TryRegisterJoinAttempt(roomId, "10.0.0.1", window, 2, out _);
        var blocked = service.TryRegisterJoinAttempt(roomId, "10.0.0.1", window, 2, out var retryAfter);

        // Assert
        blocked.Should().BeFalse();
        retryAfter.Should().BeGreaterThan(TimeSpan.Zero);
        retryAfter.Should().BeLessThanOrEqualTo(window);
    }

    /// <summary>
    /// После истечения окна попытки снова разрешены
    /// </summary>
    [Fact]
    public void TryRegisterShouldAllowAfterWindowExpires()
    {
        // Arrange
        var roomId = Guid.NewGuid();
        var window = TimeSpan.FromMilliseconds(30);
        service.TryRegisterJoinAttempt(roomId, "10.0.0.1", window, 1, out _);
        Thread.Sleep(50);

        // Act
        var allowed = service.TryRegisterJoinAttempt(roomId, "10.0.0.1", window, 1, out _);

        // Assert
        allowed.Should().BeTrue();
    }

    /// <summary>
    /// Отключённый лимит (0) разрешает любые попытки
    /// </summary>
    [Fact]
    public void TryRegisterShouldAllowWithDisabledLimit()
    {
        // Act
        var allowed = service.TryRegisterJoinAttempt(Guid.NewGuid(), "10.0.0.1",
            TimeSpan.FromMinutes(1), 0, out var retryAfter);

        // Assert
        allowed.Should().BeTrue();
        retryAfter.Should().Be(TimeSpan.Zero);
    }

    /// <summary>
    /// Разные IP не влияют на лимиты друг друга
    /// </summary>
    [Fact]
    public void TryRegisterShouldTrackIpsIndependently()
    {
        // Arrange
        var roomId = Guid.NewGuid();
        var window = TimeSpan.FromMinutes(1);
        service.TryRegisterJoinAttempt(roomId, "10.0.0.1", window, 1, out _);

        // Act
        var allowedForOtherIp = service.TryRegisterJoinAttempt(roomId, "10.0.0.2", window, 1, out _);

        // Assert
        allowedForOtherIp.Should().BeTrue();
    }

    /// <summary>
    /// Разные комнаты не влияют на лимиты друг друга
    /// </summary>
    [Fact]
    public void TryRegisterShouldTrackRoomsIndependently()
    {
        // Arrange
        var window = TimeSpan.FromMinutes(1);
        service.TryRegisterJoinAttempt(Guid.NewGuid(), "10.0.0.1", window, 1, out _);

        // Act
        var allowedInOtherRoom = service.TryRegisterJoinAttempt(Guid.NewGuid(), "10.0.0.1", window, 1, out _);

        // Assert
        allowedInOtherRoom.Should().BeTrue();
    }

    /// <summary>
    /// Очистка комнаты сбрасывает учёт попыток
    /// </summary>
    [Fact]
    public void ClearRoomShouldResetState()
    {
        // Arrange
        var roomId = Guid.NewGuid();
        var window = TimeSpan.FromMinutes(1);
        service.TryRegisterJoinAttempt(roomId, "10.0.0.1", window, 1, out _);

        // Act
        service.ClearRoom(roomId);
        var allowed = service.TryRegisterJoinAttempt(roomId, "10.0.0.1", window, 1, out _);

        // Assert
        allowed.Should().BeTrue();
    }
}
