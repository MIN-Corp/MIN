using FluentAssertions;
using MIN.Cli.Commands.Chat;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Chat.Messaging;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Models;
using MIN.Core.Stores.Contracts.Registries.Interfaces;
using MIN.FileTransfer.Messaging;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Cli.Contracts.Interfaces;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Chat;

/// <summary>
/// Тесты <see cref="EditCommand"/>
/// </summary>
public class EditCommandTests
{
    private readonly Mock<IChatMessageService> chatMessageService = new();
    private readonly Mock<IRoomFactory> roomFactory = new();
    private readonly RoomSelection selection = new();
    private readonly FakeConsole console = new();

    private ICliCommand CreateCommand() => new EditCommand(chatMessageService.Object, roomFactory.Object, selection, console);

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
    /// Редактирование должно работать по номеру из `chat`
    /// </summary>
    [Fact]
    public async Task ExecuteShouldEditMessageByIndex()
    {
        var m1 = new ChatTextMessage { Content = "первое" };
        var m2 = new ChatTextMessage { Content = "второе" };
        var roomId = SetupContext(m1, m2);

        await CreateCommand().ExecuteAsync(["2", "исправлено"], CancellationToken.None);

        chatMessageService.Verify(s => s.EditTextMessageAsync(roomId, m2.Id, "исправлено", It.IsAny<CancellationToken>()), Times.Once);
        console.Output.Should().Contain("обновлено");
    }

    /// <summary>
    /// Нетекстовые сообщения редактировать нельзя
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnNonTextMessage()
    {
        SetupContext(new FileMetadataMessage { FileName = "a.pdf" });

        // Act
        var act = () => CreateCommand().ExecuteAsync(["1", "текст"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*только текстовые*");
        chatMessageService.Verify(s => s.EditTextMessageAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Редактирование без нового текста должно давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnMissingText()
    {
        SetupContext(new ChatTextMessage());

        // Act
        var act = () => CreateCommand().ExecuteAsync(["1"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*новый текст*");
        chatMessageService.Verify(s => s.EditTextMessageAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Без выбранной комнаты сообщения не читаются
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHintWhenNoRoomSelected()
    {
        await CreateCommand().ExecuteAsync(["1", "текст"], CancellationToken.None);

        roomFactory.Verify(f => f.GetOrCreateContext(It.IsAny<Guid>()), Times.Never);
        console.Output.Should().Contain("Комната не выбрана");
    }

    /// <summary>
    /// Разрешение должно работать по номеру
    /// </summary>
    [Fact]
    public void ResolveMessageShouldReturnByIndex()
    {
        var m1 = new ChatTextMessage();
        var m2 = new ChatTextMessage();
        var context = SetupContext(m1, m2) is var _ ? roomFactory.Object.GetOrCreateContext(selection.CurrentRoomId!.Value) : null!;

        EditCommand.ResolveMessage(context, "2").Id.Should().Be(m2.Id);
    }

        /// <summary>
    /// Разрешение должно работать по полному идентификатору
    /// </summary>
    [Fact]
    public void ResolveMessageShouldReturnByFullId()
    {
        var m1 = new ChatTextMessage();
        var m2 = new ChatTextMessage();
        var context = CreateContext([m1, m2]);

        EditCommand.ResolveMessage(context, m2.Id.ToString()).Id.Should().Be(m2.Id);
    }

    /// <summary>
    /// Разрешение должно работать по уникальному префиксу Id
    /// </summary>
    [Fact]
    public void ResolveMessageShouldReturnByUniquePrefix()
    {
        var m1 = new ChatTextMessage();
        var m2 = new ChatTextMessage();
        var context = CreateContext([m1, m2]);

        EditCommand.ResolveMessage(context, m2.Id.ToString()[..8]).Id.Should().Be(m2.Id);
    }

    /// <summary>
    /// Неоднозначный префикс Id должен давать ошибку
    /// </summary>
    [Fact]
    public void ResolveMessageShouldFailOnAmbiguousPrefix()
    {
        var first = new ChatTextMessage { Id = new Guid("aaaa0000-0000-0000-0000-000000000000") };
        var second = new ChatTextMessage { Id = new Guid("aaaa1111-0000-0000-0000-000000000000") };
        var context = CreateContext([first, second]);

        var act = () => EditCommand.ResolveMessage(context, "aaaa");

        act.Should().Throw<CliArgsException>().WithMessage("*Неоднозначный префикс*");
    }

    /// <summary>
    /// Неизвестная цель должна давать ошибку
    /// </summary>
    [Fact]
    public void ResolveMessageShouldFailOnUnknownTarget()
    {
        var context = CreateContext([new ChatTextMessage()]);

        var act = () => EditCommand.ResolveMessage(context, "Ghost");

        act.Should().Throw<CliArgsException>().WithMessage("*Сообщение не найдено*");
    }

    /// <summary>
    /// Номер вне диапазона должен давать ошибку
    /// </summary>
    [Fact]
    public void ResolveMessageShouldFailOnOutOfRangeIndex()
    {
        var context = CreateContext([new ChatTextMessage()]);

        var act = () => EditCommand.ResolveMessage(context, "99");

        act.Should().Throw<CliArgsException>().WithMessage("*Сообщение не найдено*");
    }

    /// <summary>
    /// Создать контекст комнаты с заданными сообщениями
    /// </summary>
    private static RoomContext CreateContext(IReadOnlyList<IMessage> messages)
    {
        var roomId = Guid.NewGuid();
        var messageStore = new Mock<IMessageStore>();
        messageStore.Setup(s => s.GetRecentHistory(It.IsAny<int>())).Returns(messages);
        var services = new Mock<IServiceProvider>();
        services.Setup(sp => sp.GetService(typeof(IMessageStore))).Returns(messageStore.Object);
        services.Setup(sp => sp.GetService(typeof(IParticipantStore))).Returns(Mock.Of<IParticipantStore>());
        services.Setup(sp => sp.GetService(typeof(IParticipantConnectionRegistry))).Returns(Mock.Of<IParticipantConnectionRegistry>());
        services.Setup(sp => sp.GetService(typeof(ISubRoomManager))).Returns(Mock.Of<ISubRoomManager>());
        return new RoomContext(roomId, services.Object);
    }
}
