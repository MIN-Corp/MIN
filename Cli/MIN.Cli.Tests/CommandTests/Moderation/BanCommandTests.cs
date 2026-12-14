using FluentAssertions;
using MIN.Cli.Commands.Moderation;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Cli.Contracts.Interfaces;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Stores.Contracts.Interfaces;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Moderation;

/// <summary>
/// Тесты <see cref="BanCommand"/>
/// </summary>
public class BanCommandTests
{
    private readonly Mock<IChatRoomService> chatRoomService = new();
    private readonly Mock<IRoomStore> roomStore = new();
    private readonly RoomSelection selection = new();
    private readonly FakeConsole console = new();

    private ICliCommand CreateCommand() => new BanCommand(chatRoomService.Object, roomStore.Object, selection, console);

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
    /// По умолчанию должен ставиться постоянный бан без IP
    /// </summary>
    [Fact]
    public async Task ExecuteShouldBanPermanentlyByDefault()
    {
        var room = SetupRoom();
        var bob = room.CurrentParticipants[1];

        await CreateCommand().ExecuteAsync(["Bob"], CancellationToken.None);

        chatRoomService.Verify(s => s.BanParticipantAsync(room.Id, bob.Id, "Bob", string.Empty, BanDuration.Permanent, false, It.IsAny<CancellationToken>()), Times.Once);
        console.Output.Should().Contain("навсегда");
    }

    /// <summary>
    /// Короткая форма длительности должна разбираться в enum
    /// </summary>
    [Fact]
    public async Task ExecuteShouldParseShortDuration()
    {
        var room = SetupRoom();
        var bob = room.CurrentParticipants[1];

        await CreateCommand().ExecuteAsync(["Bob", "--duration", "1w"], CancellationToken.None);

        chatRoomService.Verify(s => s.BanParticipantAsync(room.Id, bob.Id, "Bob", string.Empty, BanDuration.Week, false, It.IsAny<CancellationToken>()), Times.Once);
        console.Output.Should().Contain("до");
    }

    /// <summary>
    /// Флаг --ip должен передаваться движку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldBanIpWhenFlagSet()
    {
        var room = SetupRoom();
        var bob = room.CurrentParticipants[1];

        await CreateCommand().ExecuteAsync(["Bob", "--ip"], CancellationToken.None);

        chatRoomService.Verify(s => s.BanParticipantAsync(room.Id, bob.Id, "Bob", string.Empty, BanDuration.Permanent, true, It.IsAny<CancellationToken>()), Times.Once);
        console.Output.Should().Contain("вместе с IP");
    }

    /// <summary>
    /// Причина должна передаваться движку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldPassReason()
    {
        var room = SetupRoom();
        var bob = room.CurrentParticipants[1];

        await CreateCommand().ExecuteAsync(["Bob", "--reason", "оскорбления"], CancellationToken.None);

        chatRoomService.Verify(s => s.BanParticipantAsync(room.Id, bob.Id, "Bob", "оскорбления", BanDuration.Permanent, false, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Неизвестная длительность должна давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnUnknownDuration()
    {
        SetupRoom();

        // Act
        var act = () => CreateCommand().ExecuteAsync(["Bob", "--duration", "5days"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*Неизвестная длительность*");
        chatRoomService.Verify(s => s.BanParticipantAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<BanDuration>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Неизвестный участник должен давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnUnknownParticipant()
    {
        SetupRoom();

        // Act
        var act = () => CreateCommand().ExecuteAsync(["Ghost"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*Участник не найден*");
    }
}
