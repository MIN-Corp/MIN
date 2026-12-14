using FluentAssertions;
using MIN.Cli.Commands.Hosting;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Core.Entities;
using MIN.Core.Stores.Contracts.Interfaces;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Hosting;

/// <summary>
/// Тесты <see cref="UseCommand"/>
/// </summary>
public class UseCommandTests
{
    private readonly Mock<IRoomStore> roomStore = new();
    private readonly Mock<IRoomFactory> roomFactory = new();
    private readonly RoomSelection selection = new();
    private readonly FakeConsole console = new();

    private ICliCommand CreateCommand() => new UseCommand(roomStore.Object, roomFactory.Object, selection, console);

    private void SetupRooms(params Room[] rooms)
    {
        roomStore.Setup(s => s.GetAllRooms()).Returns(rooms);
    }

    /// <summary>
    /// Выбор должен работать по номеру из `rooms` (онлайн-комнаты идут первыми)
    /// </summary>
    [Fact]
    public async Task ExecuteShouldSelectByIndex()
    {
        var offline = new Room { Name = "Other", IsOnline = false };
        var online = new Room { Name = "MinChess", IsOnline = true };
        SetupRooms(offline, online);

        // Act
        await CreateCommand().ExecuteAsync(["1"], CancellationToken.None);

        // Assert
        selection.CurrentRoomId.Should().Be(online.Id);
        console.Output.Should().Contain("MinChess");
    }

    /// <summary>
    /// Офлайн-комната должна выбираться по номеру после онлайн-комнат
    /// </summary>
    [Fact]
    public async Task ExecuteShouldSelectOfflineRoomAfterOnlineOnes()
    {
        var offline = new Room { Name = "Other", IsOnline = false };
        SetupRooms(offline, new Room { Name = "MinChess", IsOnline = true });

        // Act
        await CreateCommand().ExecuteAsync(["2"], CancellationToken.None);

        // Assert
        selection.CurrentRoomId.Should().Be(offline.Id);
        console.Output.Should().Contain("офлайн");
    }

    /// <summary>
    /// Выбор должен работать по имени комнаты
    /// </summary>
    [Fact]
    public async Task ExecuteShouldSelectByName()
    {
        var room = new Room { Name = "MinChess" };
        SetupRooms(room);

        await CreateCommand().ExecuteAsync(["minchess"], CancellationToken.None);

        selection.CurrentRoomId.Should().Be(room.Id);
    }

    /// <summary>
    /// Неоднозначное имя должно давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnAmbiguousName()
    {
        SetupRooms(new Room { Name = "Test" }, new Room { Name = "test" });

        // Act
        var act = () => CreateCommand().ExecuteAsync(["test"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>()
            .WithMessage("*Комната не найдена*");
        selection.CurrentRoomId.Should().BeNull();
    }

    /// <summary>
    /// Неизвестный аргумент должен давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnUnknownTarget()
    {
        SetupRooms(new Room { Name = "MinChess" });

        // Act
        var act = () => CreateCommand().ExecuteAsync(["wat"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>()
            .WithMessage("*Комната не найдена*");
    }
}
