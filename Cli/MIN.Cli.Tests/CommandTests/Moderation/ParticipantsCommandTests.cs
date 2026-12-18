using FluentAssertions;
using MIN.Cli.Commands.Moderation;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Stores.Contracts.Interfaces;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Moderation;

/// <summary>
/// Тесты <see cref="ParticipantsCommand"/>
/// </summary>
public class ParticipantsCommandTests
{
    private readonly Mock<IRoomStore> roomStore = new();
    private readonly RoomSelection selection = new();
    private readonly FakeConsole console = new();

    private ICliCommand CreateCommand() => new ParticipantsCommand(roomStore.Object, selection, console);

    private static (Room Room, Participant Host, Participant Bob) SetupRoom()
    {
        var host = new Participant { Name = "Alice" };
        var bob = new Participant { Name = "Bob" };
        var carol = new Participant { Name = "Carol", CurrentStatus = OnlineStatus.Offline, LastSeenOnline = new DateTime(2026, 12, 14, 10, 30, 0) };
        var room = new Room { Name = "MinChess", CurrentParticipants = [host, bob, carol] };
        return (room, host, bob);
    }

    private void SetupRoom(Room room)
    {
        selection.SetRoom(room.Id);
        var current = room;
        roomStore.Setup(s => s.TryGetRoom(current.Id, out current)).Returns(true);
        roomStore.Setup(s => s.GetRoomHostParticipantId(room.Id)).Returns(room.CurrentParticipants[0].Id);
    }

    /// <summary>
    /// Хост должен идти первым и быть помечен
    /// </summary>
    [Fact]
    public async Task ExecuteShouldListHostFirst()
    {
        var (room, _, _) = SetupRoom();
        SetupRoom(room);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        var lines = console.Output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        lines[0].Should().Contain("Alice").And.Contain("[хост]");
        console.Output.Should().Contain("офлайн");
    }

    /// <summary>
    /// Без выбранной комнаты список не читается
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHintWhenNoRoomSelected()
    {
        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        roomStore.Verify(s => s.TryGetRoom(It.IsAny<Guid>(), out It.Ref<Room>.IsAny), Times.Never);
        console.Output.Should().Contain("Комната не выбрана");
    }

    /// <summary>
    /// Разрешение должно работать по номеру в списке
    /// </summary>
    [Fact]
    public void ResolveParticipantShouldReturnByIndex()
    {
        var (room, host, bob) = SetupRoom();

        var resolved = ParticipantsCommand.ResolveParticipant(room, host.Id, "2");

        resolved.Id.Should().Be(bob.Id);
    }

    /// <summary>
    /// Разрешение должно работать по имени без учёта регистра
    /// </summary>
    [Fact]
    public void ResolveParticipantShouldReturnByNameCaseInsensitive()
    {
        var (room, host, bob) = SetupRoom();

        var resolved = ParticipantsCommand.ResolveParticipant(room, host.Id, "bob");

        resolved.Id.Should().Be(bob.Id);
    }

    /// <summary>
    /// Разрешение должно работать по идентификатору
    /// </summary>
    [Fact]
    public void ResolveParticipantShouldReturnById()
    {
        var (room, host, bob) = SetupRoom();

        var resolved = ParticipantsCommand.ResolveParticipant(room, host.Id, bob.Id.ToString());

        resolved.Id.Should().Be(bob.Id);
    }

    /// <summary>
    /// Неизвестный участник должен давать ошибку
    /// </summary>
    [Fact]
    public void ResolveParticipantShouldFailOnUnknownTarget()
    {
        var (room, host, _) = SetupRoom();

        var act = () => ParticipantsCommand.ResolveParticipant(room, host.Id, "Ghost");

        act.Should().Throw<CliArgsException>().WithMessage("*Участник не найден*");
    }

    /// <summary>
    /// Неоднозначное имя должно давать ошибку
    /// </summary>
    [Fact]
    public void ResolveParticipantShouldFailOnAmbiguousName()
    {
        var host = new Participant { Name = "Alice" };
        var first = new Participant { Name = "test" };
        var second = new Participant { Name = "Test" };
        var room = new Room { Name = "MinChess", CurrentParticipants = [host, first, second] };

        var act = () => ParticipantsCommand.ResolveParticipant(room, host.Id, "test");

        act.Should().Throw<CliArgsException>().WithMessage("*Неоднозначное*");
    }

    /// <summary>
    /// Номер вне диапазона должен трактоваться как имя и давать ошибку
    /// </summary>
    [Fact]
    public void ResolveParticipantShouldFailOnOutOfRangeIndex()
    {
        var (room, host, _) = SetupRoom();

        var act = () => ParticipantsCommand.ResolveParticipant(room, host.Id, "99");

        act.Should().Throw<CliArgsException>().WithMessage("*Участник не найден*");
    }
}
