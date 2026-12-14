using FluentAssertions;
using MIN.Cli.Commands.Hosting;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Services.Contracts.Interfaces.Lifecycle;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Transport.Contracts.Models;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Hosting;

/// <summary>
/// Тесты <see cref="HostCommand"/>
/// </summary>
public class HostCommandTests
{
    private readonly Mock<IRoomLifecycleManager> lifecycle = new();
    private readonly Mock<IRoomStore> roomStore = new();
    private readonly Mock<IRoomFactory> roomFactory = new();
    private readonly RoomSelection selection = new();
    private readonly FakeConsole console = new();

    private ICliCommand CreateCommand() => new HostCommand(lifecycle.Object, roomStore.Object, roomFactory.Object, selection, console);

    private void SetupRooms(params Room[] rooms)
    {
        roomStore.Setup(s => s.GetAllRooms()).Returns(rooms);
        foreach (var room in rooms)
        {
            var current = room;
            roomStore
                .Setup(s => s.TryGetRoom(current.Id, out current))
                .Returns(true);
        }
    }

    private void SetupHosting(Room hosted)
    {
        lifecycle.Setup(s => s.StartHostingAsync(It.IsAny<RoomInfo>(), It.IsAny<NetworkOptions>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Room(hosted) { ConnectionAddresses = [] });
    }

    /// <summary>
    /// Host без аргумента должен запускать текущую комнату с сохранёнными настройками
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHostCurrentRoomKeepingSettings()
    {
        var room = new Room { Name = "MinChess", IsOnline = false };
        selection.SetRoom(room.Id);
        SetupRooms(room);
        SetupHosting(room);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        lifecycle.Verify(s => s.StartHostingAsync(
            It.Is<RoomInfo>(ri => ri.Id == room.Id && ri.Name == "MinChess"),
            It.Is<NetworkOptions>(no => no.PrefferredPort == room.LocalRoomSettings.NetworkOptions.PrefferredPort),
            null,
            It.IsAny<CancellationToken>()), Times.Once);
        selection.CurrentRoomId.Should().Be(room.Id);
    }

    /// <summary>
    /// Host должен выбирать онлайн-комнату без повторного запуска
    /// </summary>
    [Fact]
    public async Task ExecuteShouldSelectAlreadyOnlineRoomWithoutHosting()
    {
        var room = new Room { Name = "MinChess", IsOnline = true };
        SetupRooms(room);

        await CreateCommand().ExecuteAsync(["1"], CancellationToken.None);

        lifecycle.Verify(s => s.StartHostingAsync(It.IsAny<RoomInfo>(), It.IsAny<NetworkOptions>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
        selection.CurrentRoomId.Should().Be(room.Id);
        console.Output.Should().Contain("уже онлайн");
    }

    /// <summary>
    /// Явный пароль должен передаваться движку для замены
    /// </summary>
    [Fact]
    public async Task ExecuteShouldPassExplicitPassword()
    {
        var room = new Room { Name = "MinChess", IsOnline = false };
        selection.SetRoom(room.Id);
        SetupRooms(room);
        SetupHosting(room);

        await CreateCommand().ExecuteAsync(["--password", "новый"], CancellationToken.None);

        lifecycle.Verify(s => s.StartHostingAsync(
            It.IsAny<RoomInfo>(), It.IsAny<NetworkOptions>(), "новый", It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Порт должен переопределять сохранённый
    /// </summary>
    [Fact]
    public async Task ExecuteShouldOverridePort()
    {
        var room = new Room { Name = "MinChess", IsOnline = false };
        selection.SetRoom(room.Id);
        SetupRooms(room);
        SetupHosting(room);

        await CreateCommand().ExecuteAsync(["--port", "7000"], CancellationToken.None);

        lifecycle.Verify(s => s.StartHostingAsync(
            It.IsAny<RoomInfo>(),
            It.Is<NetworkOptions>(no => no.PrefferredPort == 7000),
            It.IsAny<string?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Без выбранной комнаты должна выводиться подсказка
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHintWhenNoRoomSelected()
    {
        roomStore.Setup(s => s.GetAllRooms()).Returns([]);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        lifecycle.Verify(s => s.StartHostingAsync(It.IsAny<RoomInfo>(), It.IsAny<NetworkOptions>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
        console.Output.Should().Contain("Комната не выбрана");
    }
}
