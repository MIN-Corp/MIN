using FluentAssertions;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Cli.Commands.Chat;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Chat;

/// <summary>
/// Тесты <see cref="SayCommand"/>
/// </summary>
public class SayCommandTests
{
    private readonly Mock<IChatTextService> chatTextService = new();
    private readonly RoomSelection selection = new();
    private readonly FakeConsole console = new();

    private ICliCommand CreateCommand() => new SayCommand(chatTextService.Object, selection, console);

    /// <summary>
    /// Отправка должна уходить в текущую комнату
    /// </summary>
    [Fact]
    public async Task ExecuteShouldSendTextToCurrentRoom()
    {
        var roomId = Guid.NewGuid();
        selection.SetRoom(roomId);

        await CreateCommand().ExecuteAsync(["привет", "мир"], CancellationToken.None);

        chatTextService.Verify(s => s.SendTextMessageAsync(roomId, "привет мир", null, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Без выбранной комнаты отправка не выполняется
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHintWhenNoRoomSelected()
    {
        await CreateCommand().ExecuteAsync(["привет"], CancellationToken.None);

        chatTextService.Verify(s => s.SendTextMessageAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()), Times.Never);
        console.Output.Should().Contain("Комната не выбрана");
    }

    /// <summary>
    /// Пустой текст должен давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnEmptyText()
    {
        selection.SetRoom(Guid.NewGuid());

        // Act
        var act = () => CreateCommand().ExecuteAsync([], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<MIN.Cli.Contracts.Exceptions.CliArgsException>()
            .WithMessage("*Ожидается текст сообщения*");
        chatTextService.Verify(
            s => s.SendTextMessageAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
