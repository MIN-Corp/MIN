using FluentAssertions;
using MIN.Cli.Commands.Moderation;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Cli.Contracts.Interfaces;
using MIN.Core.Entities;
using MIN.Core.Stores.Contracts.Interfaces;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Moderation;

/// <summary>
/// Тесты <see cref="KickCommand"/>
/// </summary>
public class KickCommandTests
{
    private readonly Mock<IChatRoomService> chatRoomService = new();
    private readonly Mock<IRoomStore> roomStore = new();
    private readonly RoomSelection selection = new();
    private readonly FakeConsole console = new();

    private ICliCommand CreateCommand() => new KickCommand(chatRoomService.Object, roomStore.Object, selection, console);

    private Room SetupRoom()
    {
        var host = new Participant { Name = "Alice" };
        var bob = new Participant { Name = "Bob" };
        var room = new Room { Name = "MinChess", CurrentParticipants = [host, bob] };
        selection.SetRoom(room.Id);
        var current = room;
        roomStore.Setup(s => s.TryGetRoom(current.Id, out current)).Returns(true);
        roomStore.Setup(s => s.GetRoomHostParticipantId(room.Id)).Returns(host.Id);
        return room;
    }

    /// <summary>
    /// Кик должен выполняться по имени с указанной причиной
    /// </summary>
    [Fact]
    public async Task ExecuteShouldKickByNameWithReason()
    {
        var room = SetupRoom();
        var bob = room.CurrentParticipants[1];

        await CreateCommand().ExecuteAsync(["Bob", "--reason", "спам"], CancellationToken.None);

        chatRoomService.Verify(s => s.KickParticipantAsync(room.Id, bob.Id, "спам", It.IsAny<CancellationToken>()), Times.Once);
        console.Output.Should().Contain("Bob").And.Contain("исключён");
    }

    /// <summary>
    /// Без причины должна передаваться пустая строка
    /// </summary>
    [Fact]
    public async Task ExecuteShouldUseEmptyReasonByDefault()
    {
        var room = SetupRoom();
        var bob = room.CurrentParticipants[1];

        await CreateCommand().ExecuteAsync(["2"], CancellationToken.None);

        chatRoomService.Verify(s => s.KickParticipantAsync(room.Id, bob.Id, string.Empty, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Неизвестный участник должен давать ошибку без вызова движка
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnUnknownParticipant()
    {
        SetupRoom();

        // Act
        var act = () => CreateCommand().ExecuteAsync(["Ghost"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*Участник не найден*");
        chatRoomService.Verify(s => s.KickParticipantAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Без выбранной комнаты кик не выполняется
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHintWhenNoRoomSelected()
    {
        await CreateCommand().ExecuteAsync(["Bob"], CancellationToken.None);

        chatRoomService.Verify(s => s.KickParticipantAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        console.Output.Should().Contain("Комната не выбрана");
    }
}
