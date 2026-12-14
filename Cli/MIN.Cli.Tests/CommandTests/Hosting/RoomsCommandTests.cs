using FluentAssertions;
using MIN.Chat.Messaging;
using MIN.Cli.Commands.Hosting;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Core.Entities;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Models;
using MIN.Core.Stores.Contracts.Registries.Interfaces;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Hosting;

/// <summary>
/// Тесты <see cref="RoomsCommand"/>
/// </summary>
public class RoomsCommandTests
{
    private readonly Mock<IRoomStore> roomStore = new();
    private readonly Mock<IRoomFactory> roomFactory = new();
    private readonly RoomSelection selection = new();
    private readonly FakeConsole console = new();

    private ICliCommand CreateCommand() => new RoomsCommand(roomStore.Object, roomFactory.Object, selection, console);

    /// <summary>
    /// Комнаты должны идти по времени последней активности
    /// </summary>
    [Fact]
    public async Task ExecuteShouldListRoomsByLastActivity()
    {
        roomStore.Setup(s => s.GetAllRooms()).Returns([
            new Room { Name = "Old", IsOnline = false, CreatedAt = new DateTime(2026, 12, 1) },
            new Room { Name = "Fresh", IsOnline = false, CreatedAt = new DateTime(2026, 12, 14) },
        ]);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        console.Output.Should().Contain("1. ").And.Contain("Fresh");
        console.Output.Should().Contain("2. ").And.Contain("Old");
    }

    /// <summary>
    /// Комната со свежим сообщением должна подниматься выше по активности
    /// </summary>
    [Fact]
    public async Task ExecuteShouldOrderByLastMessageTimestamp()
    {
        var oldRoom = new Room { Name = "Old", CreatedAt = new DateTime(2026, 12, 14) };
        var activeRoom = new Room { Name = "Active", CreatedAt = new DateTime(2026, 12, 1) };
        roomStore.Setup(s => s.GetAllRooms()).Returns([oldRoom, activeRoom]);

        var activeContext = CreateContextWithLastMessage(activeRoom.Id, new DateTime(2026, 12, 14, 12, 0, 0));
        roomFactory.Setup(f => f.GetRoomContext(activeRoom.Id)).Returns(activeContext);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        console.Output.Should().Contain("1. ").And.Contain("Active");
        console.Output.Should().Contain("2. ").And.Contain("Old");
    }

    /// <summary>
    /// Текущая комната должна быть помечена
    /// </summary>
    [Fact]
    public async Task ExecuteShouldMarkCurrentRoom()
    {
        var room = new Room { Name = "MinChess", IsOnline = true };
        roomStore.Setup(s => s.GetAllRooms()).Returns([room]);
        selection.SetRoom(room.Id);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        console.Output.Should().Contain("<-- текущая");
    }

    /// <summary>
    /// При отсутствии комнат должна выводиться подсказка
    /// </summary>
    [Fact]
    public async Task ExecuteShouldShowHintWhenNoRooms()
    {
        roomStore.Setup(s => s.GetAllRooms()).Returns([]);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        console.Output.Should().Contain("Комнат нет").And.Contain("create --name");
    }

    private RoomContext CreateContextWithLastMessage(Guid roomId, DateTime timestamp)
    {
        var messageStore = new Mock<IMessageStore>();
        messageStore.Setup(s => s.GetLastMessage()).Returns(new ChatTextMessage { Timestamp = timestamp });

        var services = new Mock<IServiceProvider>();
        services.Setup(sp => sp.GetService(typeof(IMessageStore))).Returns(messageStore.Object);
        services.Setup(sp => sp.GetService(typeof(IParticipantStore))).Returns(Mock.Of<IParticipantStore>());
        services.Setup(sp => sp.GetService(typeof(IParticipantConnectionRegistry))).Returns(Mock.Of<IParticipantConnectionRegistry>());
        services.Setup(sp => sp.GetService(typeof(ISubRoomManager))).Returns(Mock.Of<ISubRoomManager>());

        return new RoomContext(roomId, services.Object);
    }
}
