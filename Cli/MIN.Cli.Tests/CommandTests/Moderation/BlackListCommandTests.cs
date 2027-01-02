using FluentAssertions;
using MIN.Cli.Commands.Moderation;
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
/// Тесты <see cref="BlackListCommand"/>
/// </summary>
public class BlackListCommandTests
{
    private readonly Mock<IRoomService> chatRoomService = new();
    private readonly RoomSelection selection = new();
    private readonly FakeConsole console = new();

    private ICliCommand CreateCommand() => new BlackListCommand(chatRoomService.Object, selection, console);

    /// <summary>
    /// Список должен печатать имена, причины и идентификаторы
    /// </summary>
    [Fact]
    public async Task ExecuteShouldListBans()
    {
        var roomId = Guid.NewGuid();
        selection.SetRoom(roomId);
        chatRoomService
            .Setup(s => s.GetBannedParticipantsAsync(roomId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new BanInfo(Guid.NewGuid(), "Bob", "спам", DateTimeOffset.Now.AddDays(1)),
                new BanInfo(Guid.NewGuid(), "Carol", "оскорбления", DateTimeOffset.Now.AddDays(7), "192.168.1.5", true),
            ]);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        console.Output.Should().Contain("Bob").And.Contain("спам").And.Contain("Carol").And.Contain("192.168.1.5");
    }

    /// <summary>
    /// Пустой список должен сообщаться
    /// </summary>
    [Fact]
    public async Task ExecuteShouldShowEmptyMessage()
    {
        var roomId = Guid.NewGuid();
        selection.SetRoom(roomId);
        chatRoomService
            .Setup(s => s.GetBannedParticipantsAsync(roomId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        console.Output.Should().Contain("Чёрный список пуст");
    }

    /// <summary>
    /// Без выбранной комнаты список не читается
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHintWhenNoRoomSelected()
    {
        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        chatRoomService.Verify(s => s.GetBannedParticipantsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        console.Output.Should().Contain("Комната не выбрана");
    }
}
