using FluentAssertions;
using MIN.Core.Transport.UdpSockets.Helpers;
using Xunit;

namespace MIN.Core.Transport.Tests;

/// <summary>
/// Тесты на выбор udp соединений для выселения
/// </summary>
public class UdpConnectionEvictionTests
{
    /// <summary>
    /// Соединения без активности дольше таймаута должны выбираться, свежие — оставаться
    /// </summary>
    [Fact]
    public void SelectStaleShouldReturnOnlyIdleConnections()
    {
        // Arrange
        var staleId = Guid.NewGuid();
        var freshId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var lastSeen = new Dictionary<Guid, DateTime>
        {
            [staleId] = now.AddMinutes(-10),
            [freshId] = now.AddMinutes(-1),
        };

        // Act
        var stale = UdpConnectionEviction.SelectStale(lastSeen, now, TimeSpan.FromMinutes(5));

        // Assert
        stale.Should().BeEquivalentTo([staleId]);
    }

    /// <summary>
    /// При переполнении лимита должны выбираться наименее активные соединения
    /// </summary>
    [Fact]
    public void SelectLeastActiveShouldReturnOldestOverLimit()
    {
        // Arrange
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var third = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var lastSeen = new Dictionary<Guid, DateTime>
        {
            [first] = now.AddMinutes(-9),
            [second] = now.AddMinutes(-2),
            [third] = now,
        };

        // Act
        var evicted = UdpConnectionEviction.SelectLeastActive(lastSeen, 1);

        // Assert
        evicted.Should().BeEquivalentTo([first, second]);
    }

    /// <summary>
    /// До лимита ничего не выселяется
    /// </summary>
    [Fact]
    public void SelectLeastActiveShouldReturnEmptyUnderLimit()
    {
        // Arrange
        var lastSeen = new Dictionary<Guid, DateTime>
        {
            [Guid.NewGuid()] = DateTime.UtcNow,
            [Guid.NewGuid()] = DateTime.UtcNow,
        };

        // Act
        var evicted = UdpConnectionEviction.SelectLeastActive(lastSeen, 512);

        // Assert
        evicted.Should().BeEmpty();
    }
}
