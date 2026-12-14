using FluentAssertions;
using MIN.Cli.Infrastructure.Services;
using Xunit;

namespace MIN.Cli.Tests.ServiceTests;

/// <summary>
/// Тесты <see cref="RoomSelection"/>
/// </summary>
public class RoomSelectionTests
{
    /// <summary>
    /// Выбор должен обновлять текущую комнату
    /// </summary>
    [Fact]
    public void SetRoomShouldUpdateCurrentRoomId()
    {
        var selection = new RoomSelection();
        var roomId = Guid.NewGuid();

        selection.SetRoom(roomId);

        selection.CurrentRoomId.Should().Be(roomId);
    }

    /// <summary>
    /// Сброс должен очищать выбор
    /// </summary>
    [Fact]
    public void ClearShouldResetSelection()
    {
        var selection = new RoomSelection();
        selection.SetRoom(Guid.NewGuid());

        selection.Clear();

        selection.CurrentRoomId.Should().BeNull();
    }
}
