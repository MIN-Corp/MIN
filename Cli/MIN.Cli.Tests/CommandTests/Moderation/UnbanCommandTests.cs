using FluentAssertions;
using MIN.Cli.Commands.Moderation;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Cli.Contracts.Interfaces;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Services.Contracts.Interfaces.Helpers;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Moderation;

/// <summary>
/// Тесты <see cref="UnbanCommand"/>
/// </summary>
public class UnbanCommandTests
{
    private readonly Mock<IRoomService> chatRoomService = new();
    private readonly RoomSelection selection = new();
    private readonly FakeConsole console = new();

    private ICliCommand CreateCommand() => new UnbanCommand(chatRoomService.Object, selection, console);

    private (Guid RoomId, BanInfo Ban) SetupBans(params BanInfo[] bans)
    {
        var roomId = Guid.NewGuid();
        selection.SetRoom(roomId);
        chatRoomService
            .Setup(s => s.GetBannedParticipantsAsync(roomId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(bans);
        return (roomId, bans.FirstOrDefault()!);
    }

    /// <summary>
    /// Разбан должен работать по имени без учёта регистра
    /// </summary>
    [Fact]
    public async Task ExecuteShouldUnbanByName()
    {
        var (roomId, ban) = SetupBans(new BanInfo(Guid.NewGuid(), "Bob", "спам", DateTimeOffset.Now.AddDays(1)));

        await CreateCommand().ExecuteAsync(["bob"], CancellationToken.None);

        chatRoomService.Verify(s => s.UnbanParticipantAsync(roomId, ban.ParticipantId, It.IsAny<CancellationToken>()), Times.Once);
        console.Output.Should().Contain("Bob").And.Contain("разбанен");
    }

    /// <summary>
    /// Разбан должен работать по идентификатору
    /// </summary>
    [Fact]
    public async Task ExecuteShouldUnbanById()
    {
        var (roomId, ban) = SetupBans(new BanInfo(Guid.NewGuid(), "Bob", "спам", DateTimeOffset.Now.AddDays(1)));

        await CreateCommand().ExecuteAsync([ban.ParticipantId.ToString()], CancellationToken.None);

        chatRoomService.Verify(s => s.UnbanParticipantAsync(roomId, ban.ParticipantId, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Неизвестный бан должен давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailWhenBanNotFound()
    {
        SetupBans(new BanInfo(Guid.NewGuid(), "Bob", "спам", DateTimeOffset.Now.AddDays(1)));

        // Act
        var act = () => CreateCommand().ExecuteAsync(["Ghost"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*Бан не найден*");
        chatRoomService.Verify(s => s.UnbanParticipantAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Неоднозначное имя должно давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnAmbiguousName()
    {
        SetupBans(
            new BanInfo(Guid.NewGuid(), "Bob", "первый", DateTimeOffset.Now.AddDays(1)),
            new BanInfo(Guid.NewGuid(), "Bob", "второй", DateTimeOffset.Now.AddDays(2)));

        // Act
        var act = () => CreateCommand().ExecuteAsync(["Bob"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*Неоднозначное имя*");
        chatRoomService.Verify(s => s.UnbanParticipantAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
