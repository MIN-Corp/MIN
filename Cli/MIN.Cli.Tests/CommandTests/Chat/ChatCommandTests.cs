using FluentAssertions;
using MIN.Chat.Messaging;
using MIN.Cli.Commands.Chat;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Models;
using MIN.Core.Stores.Contracts.Registries.Interfaces;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Chat;

/// <summary>
/// Тесты <see cref="ChatCommand"/>
/// </summary>
public class ChatCommandTests
{
    private readonly Mock<IRoomFactory> roomFactory = new();
    private readonly RoomSelection selection = new();
    private readonly FakeConsole console = new();

    private ICliCommand CreateCommand() => new ChatCommand(roomFactory.Object, selection, console);

    /// <summary>
    /// Просмотр должен печатать последние сообщения в хронологическом порядке
    /// </summary>
    [Fact]
    public async Task ExecuteShouldPrintRecentHistory()
    {
        var roomId = Guid.NewGuid();
        selection.SetRoom(roomId);
        SetupContext(roomId, new ChatTextMessage { Content = "привет", SenderName = "Боб", Timestamp = new DateTime(2026, 12, 13, 12, 1, 0) });

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        console.Output.Should().Contain("[12:01] Боб: привет");
    }

    /// <summary>
    /// С флагом --id должны выводиться короткие идентификаторы сообщений
    /// </summary>
    [Fact]
    public async Task ExecuteShouldPrintMessageIdsOnDemand()
    {
        var message = new ChatTextMessage { Content = "привет", SenderName = "Боб" };
        var roomId = Guid.NewGuid();
        selection.SetRoom(roomId);
        SetupContext(roomId, message);

        await CreateCommand().ExecuteAsync(["--id"], CancellationToken.None);

        console.Output.Should().Contain($"[{message.Id.ToString()[..8]}]");
    }

    /// <summary>
    /// Без флага --id идентификаторы не выводятся
    /// </summary>
    [Fact]
    public async Task ExecuteShouldNotPrintIdsByDefault()
    {
        var message = new ChatTextMessage { Content = "привет", SenderName = "Боб", Timestamp = new DateTime(2026, 12, 13, 12, 0, 0) };
        var roomId = Guid.NewGuid();
        selection.SetRoom(roomId);
        SetupContext(roomId, message);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        console.Output.Should().Contain("[12:00] Боб: привет").And.NotContain(message.Id.ToString()[..8]);
    }

    /// <summary>
    /// Без выбранной комнаты история не читается
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHintWhenNoRoomSelected()
    {
        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        roomFactory.Verify(f => f.GetOrCreateContext(It.IsAny<Guid>()), Times.Never);
        console.Output.Should().Contain("Комната не выбрана");
    }

    /// <summary>
    /// Строки истории должны нумероваться как для edit/delete
    /// </summary>
    [Fact]
    public async Task ExecuteShouldNumberHistoryLines()
    {
        var first = new ChatTextMessage { Content = "первое", SenderName = "Боб", Timestamp = new DateTime(2026, 12, 13, 12, 1, 0) };
        var second = new ChatTextMessage { Content = "второе", SenderName = "Боб", Timestamp = new DateTime(2026, 12, 13, 12, 2, 0) };
        var roomId = Guid.NewGuid();
        selection.SetRoom(roomId);
        SetupContext(roomId, first, second);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        console.Output.Should().Contain("1 - [12:01] Боб: первое").And.Contain("2 - [12:02] Боб: второе");
    }

    private void SetupContext(Guid roomId, params IMessage[] messages)
    {
        var messageStore = new Mock<IMessageStore>();
        messageStore.Setup(s => s.GetRecentHistory(It.IsAny<int>())).Returns(messages);
        var services = new Mock<IServiceProvider>();
        services.Setup(sp => sp.GetService(typeof(IMessageStore))).Returns(messageStore.Object);
        services.Setup(sp => sp.GetService(typeof(IParticipantStore))).Returns(Mock.Of<IParticipantStore>());
        services.Setup(sp => sp.GetService(typeof(IParticipantConnectionRegistry))).Returns(Mock.Of<IParticipantConnectionRegistry>());
        services.Setup(sp => sp.GetService(typeof(ISubRoomManager))).Returns(Mock.Of<ISubRoomManager>());
        roomFactory.Setup(f => f.GetOrCreateContext(roomId)).Returns(new RoomContext(roomId, services.Object));
    }
}
