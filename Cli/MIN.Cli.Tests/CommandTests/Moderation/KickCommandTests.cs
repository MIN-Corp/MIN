using FluentAssertions;
using MIN.Cli.Commands.Moderation;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Core.Entities;
using MIN.Core.Services.Contracts.Interfaces.Helpers;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Moderation;

/// <summary>
/// Тесты <see cref="KickCommand"/>
/// </summary>
public class KickCommandTests
{
    private readonly CommandFixture fixture = new();
    private readonly Mock<IRoomService> chatRoomService = new();

    private ICliCommand CreateCommand() =>
        new KickCommand(chatRoomService.Object, fixture.RoomStore.Object, fixture.Identity.Object, fixture.Selection, fixture.Console);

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
    /// Кик должен выполняться по имени с указанной причиной
    /// </summary>
    [Fact]
    public async Task ExecuteShouldKickByNameWithReason()
    {
        var (room, bob) = SetupRoom();

        await CreateCommand().ExecuteAsync(["Bob", "--reason", "спам"], CancellationToken.None);

        chatRoomService.Verify(s => s.KickParticipantAsync(room.Id, bob.Id, "спам", It.IsAny<CancellationToken>()), Times.Once);
        fixture.Console.Output.Should().Contain("Bob").And.Contain("исключён");
    }

    /// <summary>
    /// Без причины должна передаваться пустая строка
    /// </summary>
    [Fact]
    public async Task ExecuteShouldUseEmptyReasonByDefault()
    {
        var (room, bob) = SetupRoom();

        await CreateCommand().ExecuteAsync(["2"], CancellationToken.None);

        chatRoomService.Verify(s => s.KickParticipantAsync(room.Id, bob.Id, string.Empty, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Кик самого себя должен отклоняться
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnSelfTarget()
    {
        SetupRoom();

        // Act
        var act = () => CreateCommand().ExecuteAsync(["1"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*к себе*");
        chatRoomService.Verify(s => s.KickParticipantAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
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
        fixture.Console.Output.Should().Contain("Комната не выбрана");
    }
}
