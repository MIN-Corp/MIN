using FluentAssertions;
using MIN.Cli.Commands.Chat;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Chat.Messaging;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Models;
using MIN.Core.Stores.Contracts.Registries.Interfaces;
using MIN.Cli.Contracts.Interfaces;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Chat;

/// <summary>
/// Тесты <see cref="DeleteCommand"/>
/// </summary>
public class DeleteCommandTests
{
    private readonly Mock<IChatMessageService> chatMessageService = new();
    private readonly Mock<IRoomFactory> roomFactory = new();
    private readonly RoomSelection selection = new();
    private readonly FakeConsole console = new();

    private ICliCommand CreateCommand() => new DeleteCommand(chatMessageService.Object, roomFactory.Object, selection, console);

    private Guid SetupContext(params IMessage[] messages)
    {
        var roomId = Guid.NewGuid();
        selection.SetRoom(roomId);
        var messageStore = new Mock<IMessageStore>();
        messageStore.Setup(s => s.GetRecentHistory(It.IsAny<int>())).Returns(messages);
        var services = new Mock<IServiceProvider>();
        services.Setup(sp => sp.GetService(typeof(IMessageStore))).Returns(messageStore.Object);
        services.Setup(sp => sp.GetService(typeof(IParticipantStore))).Returns(Mock.Of<IParticipantStore>());
        services.Setup(sp => sp.GetService(typeof(IParticipantConnectionRegistry))).Returns(Mock.Of<IParticipantConnectionRegistry>());
        services.Setup(sp => sp.GetService(typeof(ISubRoomManager))).Returns(Mock.Of<ISubRoomManager>());
        roomFactory.Setup(f => f.GetOrCreateContext(roomId)).Returns(new RoomContext(roomId, services.Object));
        return roomId;
    }

    /// <summary>
    /// Удаление должно работать по номеру из `chat`
    /// </summary>
    [Fact]
    public async Task ExecuteShouldDeleteMessageByIndex()
    {
        var m1 = new ChatTextMessage { Content = "первое" };
        var m2 = new ChatTextMessage { Content = "второе" };
        var roomId = SetupContext(m1, m2);

        await CreateCommand().ExecuteAsync(["2"], CancellationToken.None);

        chatMessageService.Verify(s => s.DeleteMessageAsync(roomId, m2.Id, It.IsAny<CancellationToken>()), Times.Once);
        console.Output.Should().Contain("удалено");
    }

    /// <summary>
    /// Удаление должно работать по полному идентификатору
    /// </summary>
    [Fact]
    public async Task ExecuteShouldDeleteMessageById()
    {
        var m = new ChatTextMessage();
        var roomId = SetupContext(m);

        await CreateCommand().ExecuteAsync([m.Id.ToString()], CancellationToken.None);

        chatMessageService.Verify(s => s.DeleteMessageAsync(roomId, m.Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Неизвестная цель должна давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnUnknownTarget()
    {
        SetupContext(new ChatTextMessage());

        // Act
        var act = () => CreateCommand().ExecuteAsync(["Ghost"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*Сообщение не найдено*");
        chatMessageService.Verify(s => s.DeleteMessageAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Без выбранной комнаты удаление не выполняется
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHintWhenNoRoomSelected()
    {
        await CreateCommand().ExecuteAsync(["1"], CancellationToken.None);

        roomFactory.Verify(f => f.GetOrCreateContext(It.IsAny<Guid>()), Times.Never);
        console.Output.Should().Contain("Комната не выбрана");
    }
}
