using FluentAssertions;
using MIN.Core.Services.Contracts.Interfaces.Moderation;
using MIN.Core.Services.Moderation;
using Xunit;

namespace MIN.Core.Services.Tests.Moderation;

/// <summary>
/// Тесты учёта медленного режима
/// </summary>
public class SlowModeServiceTests
{
    private readonly ISlowModeService service = new SlowModeService();

    /// <summary>
    /// Первое действие при включённом таймером разрешено
    /// </summary>
    [Fact]
    public void TryAcquireShouldAllowFirstAction()
    {
        // Act
        var allowed = service.TryAcquire(Guid.NewGuid(), Guid.NewGuid(), TimeSpan.FromSeconds(5), out var remaining);

        // Assert
        allowed.Should().BeTrue();
        remaining.Should().Be(TimeSpan.Zero);
    }

    /// <summary>
    /// Повторное действие до истечения таймера запрещено и не сбрасывает таймер
    /// </summary>
    [Fact]
    public void TryAcquireShouldBlockWithinCooldown()
    {
        // Arrange
        var roomId = Guid.NewGuid();
        var participantId = Guid.NewGuid();
        var cooldown = TimeSpan.FromSeconds(10);
        service.TryAcquire(roomId, participantId, cooldown, out _);

        // Act
        var allowed = service.TryAcquire(roomId, participantId, cooldown, out var remaining);

        // Assert
        allowed.Should().BeFalse();
        remaining.Should().BeGreaterThan(TimeSpan.Zero);
        remaining.Should().BeLessThan(cooldown);
    }

    /// <summary>
    /// После истечения таймера действие снова разрешено
    /// </summary>
    [Fact]
    public void TryAcquireShouldAllowAfterCooldown()
    {
        // Arrange
        var roomId = Guid.NewGuid();
        var participantId = Guid.NewGuid();
        service.TryAcquire(roomId, participantId, TimeSpan.FromMilliseconds(30), out _);
        Thread.Sleep(40);

        // Act
        var allowed = service.TryAcquire(roomId, participantId, TimeSpan.FromMilliseconds(30), out _);

        // Assert
        allowed.Should().BeTrue();
    }

    /// <summary>
    /// Нулевой таймер означает отключённый медленный режим
    /// </summary>
    [Fact]
    public void TryAcquireShouldAllowWithZeroCooldown()
    {
        // Act
        var allowed = service.TryAcquire(Guid.NewGuid(), Guid.NewGuid(), TimeSpan.Zero, out _);

        // Assert
        allowed.Should().BeTrue();
    }

    /// <summary>
    /// Состояние разных комнат независимо
    /// </summary>
    [Fact]
    public void TryAcquireShouldTrackRoomsIndependently()
    {
        // Arrange
        var participantId = Guid.NewGuid();
        var firstRoomId = Guid.NewGuid();
        var secondRoomId = Guid.NewGuid();
        var cooldown = TimeSpan.FromSeconds(10);
        service.TryAcquire(firstRoomId, participantId, cooldown, out _);

        // Act
        var allowedInOtherRoom = service.TryAcquire(secondRoomId, participantId, cooldown, out _);

        // Assert
        allowedInOtherRoom.Should().BeTrue();
    }

    /// <summary>
    /// Состояние разных участников независимо
    /// </summary>
    [Fact]
    public void TryAcquireShouldTrackParticipantsIndependently()
    {
        // Arrange
        var roomId = Guid.NewGuid();
        var firstParticipantId = Guid.NewGuid();
        var secondParticipantId = Guid.NewGuid();
        var cooldown = TimeSpan.FromSeconds(10);
        service.TryAcquire(roomId, firstParticipantId, cooldown, out _);

        // Act
        var allowedForOther = service.TryAcquire(roomId, secondParticipantId, cooldown, out _);

        // Assert
        allowedForOther.Should().BeTrue();
    }

    /// <summary>
    /// Очистка комнаты сбрасывает состояние медленного режима
    /// </summary>
    [Fact]
    public void ClearRoomShouldResetState()
    {
        // Arrange
        var roomId = Guid.NewGuid();
        var participantId = Guid.NewGuid();
        service.TryAcquire(roomId, participantId, TimeSpan.FromSeconds(10), out _);

        // Act
        service.ClearRoom(roomId);
        var allowed = service.TryAcquire(roomId, participantId, TimeSpan.FromSeconds(10), out _);

        // Assert
        allowed.Should().BeTrue();
    }

    /// <summary>
    /// Сброс участника должен снимать таймер сразу
    /// </summary>
    [Fact]
    public void ClearParticipantShouldResetCooldown()
    {
        // Arrange
        var roomId = Guid.NewGuid();
        var participantId = Guid.NewGuid();
        service.TryAcquire(roomId, participantId, TimeSpan.FromSeconds(10), out _);

        // Act
        service.ClearParticipant(roomId, participantId);

        // Assert
        var allowed = service.TryAcquire(roomId, participantId, TimeSpan.FromSeconds(10), out _);
        allowed.Should().BeTrue();
    }
}
