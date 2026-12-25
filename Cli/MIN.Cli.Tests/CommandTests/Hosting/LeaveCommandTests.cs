using FluentAssertions;
using MIN.Cli.Commands.Hosting;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Tests.Fixtures;
using MIN.Core.Services.Contracts.Interfaces.Lifecycle;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Hosting;

/// <summary>
/// Тесты <see cref="LeaveCommand"/>
/// </summary>
public class LeaveCommandTests
{
    private readonly CommandFixture fixture = new();
    private readonly Mock<IRoomLifecycleManager> lifecycle = new();

    private ICliCommand CreateCommand()
        => new LeaveCommand(lifecycle.Object, fixture.RoomStore.Object, fixture.Registry.Object, fixture.Selection, fixture.Identity.Object, fixture.Console);

    /// <summary>
    /// Выход должен отключаться по живому подключению и снимать выбор
    /// </summary>
    [Fact]
    public async Task ExecuteShouldDisconnectAndClearSelection()
    {
        var room = fixture.CreateRoom("ClientRoom", online: true, hosted: false);
        fixture.Selection.SetRoom(room.Id);
        fixture.SetupRooms(room);
        var connectionId = Guid.NewGuid();
        fixture.Registry.Setup(s => s.TryGetClientConnectionIdByRoomId(room.Id, out connectionId)).Returns(true);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        lifecycle.Verify(s => s.DisconnectAsync(room.Id, connectionId), Times.Once);
        fixture.Selection.CurrentRoomId.Should().BeNull();
        fixture.Console.Output.Should().Contain("Отключено").And.Contain("ClientRoom");
    }

    /// <summary>
    /// Выход из хостовой комнаты должен отклоняться
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnHostRoom()
    {
        var room = fixture.CreateRoom("MinChess", online: true, hosted: true);
        fixture.Selection.SetRoom(room.Id);
        fixture.SetupRooms(room);

        // Act
        var act = () => CreateCommand().ExecuteAsync([], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*stop*");
        lifecycle.Verify(s => s.DisconnectAsync(It.IsAny<Guid>(), It.IsAny<Guid>()), Times.Never);
    }

    /// <summary>
    /// Без выбранной комнаты выход не выполняется
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHintWhenNoRoomSelected()
    {
        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        lifecycle.Verify(s => s.DisconnectAsync(It.IsAny<Guid>(), It.IsAny<Guid>()), Times.Never);
        fixture.Console.Output.Should().Contain("Комната не выбрана");
    }
}
