using FluentAssertions;
using MIN.Cli.Commands.Chat;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Cli.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Interfaces.Helpers;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Chat;

/// <summary>
/// Тесты <see cref="ClearChatCommand"/>
/// </summary>
public class ClearChatCommandTests
{
    private readonly CommandFixture fixture = new();
    private readonly Mock<IMessageService> chatMessageService = new();

    private ICliCommand CreateCommand() =>
        new ClearChatCommand(chatMessageService.Object, selection: fixture.Selection, console: fixture.Console);

    /// <summary>
    /// Очистка должна выполняться для текущей комнаты
    /// </summary>
    [Fact]
    public async Task ExecuteShouldClearHistory()
    {
        var roomId = Guid.NewGuid();
        fixture.Selection.SetRoom(roomId);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        chatMessageService.Verify(s => s.ClearMessageHistoryAsync(roomId, It.IsAny<CancellationToken>()), Times.Once);
        fixture.Console.Output.Should().Contain("очищена");
    }

    /// <summary>
    /// Без выбранной комнаты очистка не выполняется
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHintWhenNoRoomSelected()
    {
        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        chatMessageService.Verify(s => s.ClearMessageHistoryAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        fixture.Console.Output.Should().Contain("Комната не выбрана");
    }
}
