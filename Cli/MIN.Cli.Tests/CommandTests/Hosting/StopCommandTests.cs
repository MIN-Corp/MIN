using FluentAssertions;
using MIN.Cli.Commands.Hosting;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Core.Entities;
using MIN.Core.Services.Contracts.Interfaces.Lifecycle;
using MIN.Core.Stores.Contracts.Interfaces;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Hosting;

/// <summary>
/// Тесты <see cref="StopCommand"/>
/// </summary>
public class StopCommandTests
{
    private readonly Mock<IRoomLifecycleManager> lifecycle = new();
    private readonly Mock<IRoomStore> roomStore = new();
    private readonly RoomSelection selection = new();
    private readonly FakeConsole console = new();

    private ICliCommand CreateCommand() => new StopCommand(lifecycle.Object, roomStore.Object, selection, console);

    /// <summary>
    /// Остановка должна останавливать текущую комнату и сбрасывать выбор
    /// </summary>
    [Fact]
    public async Task ExecuteShouldStopCurrentRoomAndClearSelection()
    {
        var room = new Room { Name = "MinChess" };
        selection.SetRoom(room.Id);
        var current = room;
        roomStore.Setup(s => s.TryGetRoom(current.Id, out current)).Returns(true);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        lifecycle.Verify(s => s.StopHostingAsync(room.Id), Times.Once);
        selection.CurrentRoomId.Should().BeNull();
        console.Output.Should().Contain("MinChess").And.Contain("остановлена");
    }

    /// <summary>
    /// Без выбранной комнаты остановка не выполняется
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHintWhenNoRoomSelected()
    {
        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        lifecycle.Verify(s => s.StopHostingAsync(It.IsAny<Guid>()), Times.Never);
        console.Output.Should().Contain("Комната не выбрана");
    }
}
