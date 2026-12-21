using FluentAssertions;
using MIN.Chat.Messaging;
using MIN.Cli.Commands.Hosting;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Models;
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
    private readonly CommandFixture fixture = new();

    private ICliCommand CreateCommand() =>
        new RoomsCommand(fixture.RoomStore.Object, fixture.RoomFactory.Object, fixture.Identity.Object, fixture.Selection, fixture.Console);

    /// <summary>
    /// Хост и клиентские комнаты должны помечаться ролью
    /// </summary>
    [Fact]
    public async Task ExecuteShouldMarkHostAndClientRooms()
    {
        fixture.SetupRooms(
            fixture.CreateRoom("MinChess", online: true, hosted: true),
            fixture.CreateRoom("Other", online: false, hosted: false));

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        fixture.Console.Output.Should().Contain("вы хост").And.Contain("вы клиент");
        fixture.Console.Output.Should().Contain("1. [*] MinChess").And.Contain("2. [ ] Other");
    }

    /// <summary>
    /// Комнаты должны идти по времени последней активности
    /// </summary>
    [Fact]
    public async Task ExecuteShouldListRoomsByLastActivity()
    {
        fixture.RoomStore.Setup(s => s.GetAllRooms()).Returns([
            new Room { Name = "Old", IsOnline = false, CreatedAt = new DateTime(2026, 12, 1) },
            new Room { Name = "Fresh", IsOnline = false, CreatedAt = new DateTime(2026, 12, 14) },
        ]);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        fixture.Console.Output.Should().Contain("1. ").And.Contain("Fresh");
        fixture.Console.Output.Should().Contain("2. ").And.Contain("Old");
    }

    /// <summary>
    /// Комната со свежим сообщением должна подниматься выше по активности
    /// </summary>
    [Fact]
    public async Task ExecuteShouldOrderByLastMessageTimestamp()
    {
        var oldRoom = new Room { Name = "Old", CreatedAt = new DateTime(2026, 12, 14) };
        var activeRoom = new Room { Name = "Active", CreatedAt = new DateTime(2026, 12, 1) };
        fixture.RoomStore.Setup(s => s.GetAllRooms()).Returns([oldRoom, activeRoom]);

        var messageStore = new Mock<IMessageStore>();
        messageStore.Setup(s => s.GetLastMessage()).Returns(new ChatTextMessage { Timestamp = new DateTime(2026, 12, 14, 12, 0, 0) });
        var services = new Mock<IServiceProvider>();
        services.Setup(sp => sp.GetService(typeof(IMessageStore))).Returns(messageStore.Object);
        services.Setup(sp => sp.GetService(typeof(IParticipantStore))).Returns(Mock.Of<IParticipantStore>());
        services.Setup(sp => sp.GetService(typeof(IParticipantConnectionRegistry))).Returns(Mock.Of<IParticipantConnectionRegistry>());
        services.Setup(sp => sp.GetService(typeof(ISubRoomManager))).Returns(Mock.Of<ISubRoomManager>());
        fixture.RoomFactory.Setup(f => f.GetRoomContext(activeRoom.Id)).Returns(new RoomContext(activeRoom.Id, services.Object));

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        fixture.Console.Output.Should().Contain("1. ").And.Contain("Active");
        fixture.Console.Output.Should().Contain("2. ").And.Contain("Old");
    }

    /// <summary>
    /// Список комнат должен показывать участников онлайн и лимит
    /// </summary>
    [Fact]
    public async Task ExecuteShouldShowOnlineParticipantsAndLimit()
    {
        var room = new Room
        {
            Name = "MinChess",
            IsOnline = true,
            HostParticipant = new ParticipantInfo { Id = fixture.Self.Id, Name = fixture.Self.Name },
            MaximumParticipants = 10,
            CurrentParticipants =
            [
                new Participant { Id = Guid.NewGuid(), CurrentStatus = OnlineStatus.Online },
                new Participant { Id = Guid.NewGuid(), CurrentStatus = OnlineStatus.Typing },
                new Participant { Id = Guid.NewGuid(), CurrentStatus = OnlineStatus.Offline },
            ],
        };
        fixture.SetupRooms(room);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        fixture.Console.Output.Should().Contain("2/3 уч.").And.Contain("лимит: 10");
    }

    /// <summary>
    /// Текущая комната должна быть помечена
    /// </summary>
    [Fact]
    public async Task ExecuteShouldMarkCurrentRoom()
    {
        var room = fixture.CreateRoom("MinChess", online: true);
        fixture.SetupRooms(room);
        fixture.Selection.SetRoom(room.Id);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        fixture.Console.Output.Should().Contain("<-- текущая");
    }

    /// <summary>
    /// При отсутствии комнат должна выводиться подсказка
    /// </summary>
    [Fact]
    public async Task ExecuteShouldShowHintWhenNoRooms()
    {
        fixture.RoomStore.Setup(s => s.GetAllRooms()).Returns([]);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        fixture.Console.Output.Should().Contain("Комнат нет").And.Contain("create --name");
    }

    /// <summary>
    /// Разрешение должно работать по номеру
    /// </summary>
    [Fact]
    public void ResolveRoomShouldReturnByIndex()
    {
        fixture.SetupRooms(fixture.CreateRoom("Alpha"), fixture.CreateRoom("Beta"));

        RoomsCommand.ResolveRoom(fixture.RoomStore.Object, fixture.RoomFactory.Object, "2").Name.Should().Be("Beta");
    }

    /// <summary>
    /// Разрешение должно работать по имени без учёта регистра
    /// </summary>
    [Fact]
    public void ResolveRoomShouldReturnByNameCaseInsensitive()
    {
        fixture.SetupRooms(fixture.CreateRoom("MinChess"));

        RoomsCommand.ResolveRoom(fixture.RoomStore.Object, fixture.RoomFactory.Object, "minchess").Name.Should().Be("MinChess");
    }

    /// <summary>
    /// Разрешение должно работать по идентификатору
    /// </summary>
    [Fact]
    public void ResolveRoomShouldReturnByGuid()
    {
        var room = fixture.CreateRoom("MinChess");
        fixture.SetupRooms(room);

        RoomsCommand.ResolveRoom(fixture.RoomStore.Object, fixture.RoomFactory.Object, room.Id.ToString()).Id.Should().Be(room.Id);
    }

    /// <summary>
    /// Неоднозначное имя должно давать ошибку
    /// </summary>
    [Fact]
    public void ResolveRoomShouldFailOnAmbiguousName()
    {
        fixture.SetupRooms(fixture.CreateRoom("Test"), fixture.CreateRoom("test"));

        var act = () => RoomsCommand.ResolveRoom(fixture.RoomStore.Object, fixture.RoomFactory.Object, "test");

        act.Should().Throw<CliArgsException>().WithMessage("*Неоднозначное имя*");
    }

    /// <summary>
    /// Неизвестная цель должна давать ошибку
    /// </summary>
    [Fact]
    public void ResolveRoomShouldFailOnUnknownTarget()
    {
        fixture.SetupRooms(fixture.CreateRoom("MinChess"));

        var act = () => RoomsCommand.ResolveRoom(fixture.RoomStore.Object, fixture.RoomFactory.Object, "Ghost");

        act.Should().Throw<CliArgsException>().WithMessage("*Комната не найдена*");
    }

    /// <summary>
    /// При отсутствии комнат разрешение должно давать ошибку
    /// </summary>
    [Fact]
    public void ResolveRoomShouldFailWhenNoRooms()
    {
        fixture.RoomStore.Setup(s => s.GetAllRooms()).Returns([]);

        var act = () => RoomsCommand.ResolveRoom(fixture.RoomStore.Object, fixture.RoomFactory.Object, "1");

        act.Should().Throw<CliArgsException>().WithMessage("*Комнат нет*");
    }
}
