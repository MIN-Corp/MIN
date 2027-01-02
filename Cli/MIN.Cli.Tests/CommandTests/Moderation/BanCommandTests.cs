using FluentAssertions;
using MIN.Cli.Commands.Moderation;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Services.Contracts.Interfaces.Helpers;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Moderation;

/// <summary>
/// Тесты <see cref="BanCommand"/>
/// </summary>
public class BanCommandTests
{
    private readonly CommandFixture fixture = new();
    private readonly Mock<IRoomService> chatRoomService = new();

    private ICliCommand CreateCommand() =>
        new BanCommand(chatRoomService.Object, fixture.RoomStore.Object, fixture.Identity.Object, fixture.Selection, fixture.Console);

    /// <summary>
    /// Создать комнату с двумя участниками: мы (хост) и Bob
    /// </summary>
    private (Room Room, Participant Bob) SetupRoom()
    {
        var bob = new Participant { Name = "Bob" };
        var room = fixture.CreateRoom("MinChess", online: true, hosted: true);
        room.CurrentParticipants = [fixture.Self, bob];
        fixture.SetupRooms(room);
        fixture.Selection.SetRoom(room.Id);
        return (room, bob);
    }

    /// <summary>
    /// По умолчанию должен ставиться постоянный бан без IP
    /// </summary>
    [Fact]
    public async Task ExecuteShouldBanPermanentlyByDefault()
    {
        var (room, bob) = SetupRoom();

        await CreateCommand().ExecuteAsync(["Bob"], CancellationToken.None);

        chatRoomService.Verify(s => s.BanParticipantAsync(room.Id, bob.Id, "Bob", string.Empty, BanDuration.Permanent, false, It.IsAny<CancellationToken>()), Times.Once);
        fixture.Console.Output.Should().Contain("навсегда");
    }

    /// <summary>
    /// Короткая форма длительности должна разбираться в enum
    /// </summary>
    [Fact]
    public async Task ExecuteShouldParseShortDuration()
    {
        var (room, bob) = SetupRoom();

        await CreateCommand().ExecuteAsync(["Bob", "--duration", "1w"], CancellationToken.None);

        chatRoomService.Verify(s => s.BanParticipantAsync(room.Id, bob.Id, "Bob", string.Empty, BanDuration.Week, false, It.IsAny<CancellationToken>()), Times.Once);
        fixture.Console.Output.Should().Contain("до");
    }

    /// <summary>
    /// Флаг --ip должен передаваться движку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldBanIpWhenFlagSet()
    {
        var (room, bob) = SetupRoom();

        await CreateCommand().ExecuteAsync(["Bob", "--ip"], CancellationToken.None);

        chatRoomService.Verify(s => s.BanParticipantAsync(room.Id, bob.Id, "Bob", string.Empty, BanDuration.Permanent, true, It.IsAny<CancellationToken>()), Times.Once);
        fixture.Console.Output.Should().Contain("вместе с IP");
    }

    /// <summary>
    /// Причина должна передаваться движку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldPassReason()
    {
        var (room, bob) = SetupRoom();

        await CreateCommand().ExecuteAsync(["Bob", "--reason", "оскорбления"], CancellationToken.None);

        chatRoomService.Verify(s => s.BanParticipantAsync(room.Id, bob.Id, "Bob", "оскорбления", BanDuration.Permanent, false, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Бан самого себя должен отклоняться
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnSelfTarget()
    {
        SetupRoom();

        // Act
        var act = () => CreateCommand().ExecuteAsync(["1"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*к себе*");
        chatRoomService.Verify(s => s.BanParticipantAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<BanDuration>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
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
