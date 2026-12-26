using FluentAssertions;
using MIN.Tests.Common;
using Xunit;

namespace MIN.Core.Identity.Tests;

/// <summary>
/// Тесты на <see cref="IdentityAppInstanceResolver"/>
/// </summary>
public class IdentityAppInstanceResolverTests
{
    /// <summary>
    /// Первый экземпляр занимает нулевой слот
    /// </summary>
    [Fact]
    public void ConstructorShouldAcquireFirstFreeSlot()
    {
        // Arrange
        using var temp = new TemporaryDirectory();
        var slots = Path.Combine(temp.Path, "slots");

        // Act
        using var resolver = new IdentityAppInstanceResolver(() => false, slots);

        // Assert
        resolver.Slot.Should().Be(0);
        File.Exists(Path.Combine(slots, "slot-0.lock")).Should().BeTrue();
    }

    /// <summary>
    /// Второй экземпляр занимает следующий свободный слот
    /// </summary>
    [Fact]
    public void ConstructorShouldAcquireNextSlotWhileHeld()
    {
        // Arrange
        using var temp = new TemporaryDirectory();
        var slots = Path.Combine(temp.Path, "slots");
        using var first = new IdentityAppInstanceResolver(() => false, slots);

        // Act
        using var second = new IdentityAppInstanceResolver(() => false, slots);

        // Assert
        second.Slot.Should().Be(1);
    }

    /// <summary>
    /// После освобождения слот снова доступен
    /// </summary>
    [Fact]
    public void DisposeShouldReleaseSlot()
    {
        // Arrange
        using var temp = new TemporaryDirectory();
        var slots = Path.Combine(temp.Path, "slots");
        var first = new IdentityAppInstanceResolver(() => false, slots);
        first.Dispose();

        // Act
        using var second = new IdentityAppInstanceResolver(() => false, slots);

        // Assert
        second.Slot.Should().Be(0);
    }

    /// <summary>
    /// Без каталога блокировок откатывается к крайнему слоту
    /// </summary>
    [Fact]
    public void ConstructorShouldFallbackToMaxSlotWithoutDirectory()
    {
        // Arrange / Act
        using var resolver = new IdentityAppInstanceResolver(() => false);

        // Assert
        resolver.Slot.Should().Be(IdentityAppInstanceResolver.MaxSlots);
    }
}
