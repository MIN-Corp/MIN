using FluentAssertions;
using MIN.Core.Identity.Contracts.Helpers;
using Xunit;

namespace MIN.Core.Identity.Tests;

/// <summary>
/// Тесты на <see cref="ParticipantNameSanitizer"/>
/// </summary>
public class ParticipantNameSanitizerTests
{
    /// <summary>
    /// Запрещённые символы вырезаются из имени
    /// </summary>
    [Theory]
    [InlineData("Al<ice>", "Alice")]
    [InlineData("Ми|ша?", "Миша")]
    [InlineData("  Боб  ", "Боб")]
    [InlineData(">>>", "")]
    [InlineData("", "")]
    public void SanitizeShouldStripForbiddenCharacters(string? source, string expected)
    {
        // Act
        var result = ParticipantNameSanitizer.Sanitize(source);

        // Assert
        result.Should().Be(expected);
    }

    /// <summary>
    /// Имя длиннее максимума обрезается до допустимой длины
    /// </summary>
    [Fact]
    public void SanitizeShouldTruncateLongNames()
    {
        // Arrange
        var longName = new string('а', 100);

        // Act
        var result = ParticipantNameSanitizer.Sanitize(longName);

        // Assert
        result.Should().HaveLength(ParticipantNameSanitizer.MaxNameLength);
    }

    /// <summary>
    /// Пустое имя превращается в пустую строку
    /// </summary>
    [Fact]
    public void SanitizeShouldReturnEmptyForNull()
    {
        // Act
        var result = ParticipantNameSanitizer.Sanitize(null);

        // Assert
        result.Should().BeEmpty();
    }
}
