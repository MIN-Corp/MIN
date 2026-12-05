using FluentAssertions;
using MIN.Core.Entities.Contracts.Enums;
using MIN.ScreenDemo.Services.Contracts.Constants;
using Xunit;

namespace MIN.ScreenDemo.Tests;

/// <summary>
/// Тесты профилей качества демонстрации экрана
/// </summary>
public class ScreenDemoQualityProfileTests
{
    /// <summary>
    /// Низкое качество возвращает пониженные частоту кадров, высоту и битрейт
    /// </summary>
    [Fact]
    public void GetShouldReturnLowProfile()
    {
        // Act
        var profile = ScreenDemoQualityProfile.Get(RoomScreenDemoQuality.Low);

        // Assert
        profile.Fps.Should().Be(15);
        profile.MaxFrameHeight.Should().Be(720);
        profile.TargetBitrateKbps.Should().Be(1_200);
    }

    /// <summary>
    /// Среднее качество соответствует прежним константам демонстрации
    /// </summary>
    [Fact]
    public void GetShouldReturnMediumProfile()
    {
        // Act
        var profile = ScreenDemoQualityProfile.Get(RoomScreenDemoQuality.Medium);

        // Assert
        profile.Fps.Should().Be(30);
        profile.MaxFrameHeight.Should().Be(1080);
        profile.TargetBitrateKbps.Should().Be(3_000);
    }

    /// <summary>
    /// Высокое качество возвращает повышенные разрешение и битрейт
    /// </summary>
    [Fact]
    public void GetShouldReturnHighProfile()
    {
        // Act
        var profile = ScreenDemoQualityProfile.Get(RoomScreenDemoQuality.High);

        // Assert
        profile.Fps.Should().Be(30);
        profile.MaxFrameHeight.Should().Be(1440);
        profile.TargetBitrateKbps.Should().Be(6_000);
    }

    /// <summary>
    /// Неизвестное значение качества откатывается к среднему профилю
    /// </summary>
    [Fact]
    public void GetShouldFallbackToMediumForUnknownValue()
    {
        // Act
        var profile = ScreenDemoQualityProfile.Get((RoomScreenDemoQuality)999);

        // Assert
        profile.Should().Be(ScreenDemoQualityProfile.Get(RoomScreenDemoQuality.Medium));
    }
}
