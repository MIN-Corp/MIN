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
/// Тесты <see cref="StopCommand"/>
/// </summary>
public class StopCommandTests
{
    private readonly CommandFixture fixture = new();
    private readonly Mock<IRoomLifecycleManager> lifecycle = new();

    private ICliCommand CreateCommand() =>
        new StopCommand(lifecycle.Object, fixture.RoomStore.Object, fixture.Identity.Object, fixture.Selection, fixture.Console);

    /// <summary>
    /// Остановка должна останавливать текущую комнату и сбрасывать выбор
    /// </summary>
    [Fact]
    public async Task ExecuteShouldStopCurrentRoomAndClearSelection()
    {
        var room = fixture.CreateRoom("MinChess");
        fixture.Selection.SetRoom(room.Id);
        fixture.SetupRooms(room);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        lifecycle.Verify(s => s.StopHostingAsync(room.Id), Times.Once);
        fixture.Selection.CurrentRoomId.Should().BeNull();
        fixture.Console.Output.Should().Contain("MinChess").And.Contain("остановлена");
    }

    /// <summary>
    /// Остановка клиентской комнаты должна отклоняться
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnClientRoom()
    {
        var room = fixture.CreateRoom("ClientRoom", hosted: false);
        fixture.Selection.SetRoom(room.Id);
        fixture.SetupRooms(room);

        // Act
        var act = () => CreateCommand().ExecuteAsync([], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*не являетесь хостом*");
        lifecycle.Verify(s => s.StopHostingAsync(It.IsAny<Guid>()), Times.Never);
    }

    /// <summary>
    /// Без выбранной комнаты остановка не выполняется
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHintWhenNoRoomSelected()
    {
        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        lifecycle.Verify(s => s.StopHostingAsync(It.IsAny<Guid>()), Times.Never);
        fixture.Console.Output.Should().Contain("Комната не выбрана");
    }

    /// <summary>
    /// Комната, исчезнувшая из хранилища, не должна ронять команду
    /// </summary>
    [Fact]
    public async Task ExecuteShouldClearSelectionWhenRoomMissing()
    {
        // Arrange
        var missingRoomId = Guid.NewGuid();
        fixture.Selection.SetRoom(missingRoomId);

        // Act
        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        // Assert
        lifecycle.Verify(s => s.StopHostingAsync(It.IsAny<Guid>()), Times.Never);
        fixture.Selection.CurrentRoomId.Should().BeNull();
        fixture.Console.Output.Should().Contain("не существует");
    }
}
