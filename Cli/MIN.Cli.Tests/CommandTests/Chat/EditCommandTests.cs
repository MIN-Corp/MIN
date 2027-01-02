using FluentAssertions;
using MIN.Cli.Commands.Chat;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Chat.Messaging;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Cli.Contracts.Interfaces;
using MIN.Core.Messaging.RoomRelated;
using MIN.Core.Services.Contracts.Interfaces.Helpers;
using MIN.FileTransfer.Messaging;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Chat;

/// <summary>
/// Тесты <see cref="EditCommand"/>
/// </summary>
public class EditCommandTests
{
    private readonly CommandFixture fixture = new();
    private readonly Mock<IMessageService> chatMessageService = new();

    private ICliCommand CreateCommand() =>
        new EditCommand(chatMessageService.Object, fixture.RoomFactory.Object, fixture.Identity.Object, fixture.RoomStore.Object, fixture.Selection, fixture.Console);

    /// <summary>
    /// Собственное текстовое сообщение
    /// </summary>
    private ChatTextMessage OwnText(string content) =>
        new() { Content = content, SenderId = fixture.Self.Id };

    /// <summary>
    /// Редактирование должно работать по номеру из `chat`
    /// </summary>
    [Fact]
    public async Task ExecuteShouldEditOwnMessageByIndex()
    {
        var own1 = OwnText("первое");
        var own2 = OwnText("второе");
        var roomId = Guid.NewGuid();
        fixture.Selection.SetRoom(roomId);
        fixture.SetupContext(roomId, own1, own2);
        fixture.SetupRooms(fixture.CreateRoom());

        await CreateCommand().ExecuteAsync(["2", "исправлено"], CancellationToken.None);

        chatMessageService.Verify(s => s.EditTextMessageAsync(roomId, own2.Id, "исправлено", It.IsAny<CancellationToken>()), Times.Once);
        fixture.Console.Output.Should().Contain("обновлено");
    }

    /// <summary>
    /// Чужие сообщения редактировать нельзя — даже хосту
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnForeignMessage()
    {
        var own = OwnText("моё");
        var foreign = new ChatTextMessage { Content = "чужое", SenderId = Guid.NewGuid() };
        var roomId = Guid.NewGuid();
        fixture.Selection.SetRoom(roomId);
        fixture.SetupContext(roomId, own, foreign);
        fixture.SetupRooms(fixture.CreateRoom());

        // Act
        var act = () => CreateCommand().ExecuteAsync(["2", "текст"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*не вами*");
        chatMessageService.Verify(s => s.EditTextMessageAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Превышение лимита длины должно отклоняться до отправки
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnTooLongContent()
    {
        var room = fixture.CreateRoom(online: true);
        room.Limits = new MIN.Core.Entities.Contracts.Models.RoomLimits { MaxMessageLength = 10 };
        fixture.SetupRooms(room);
        fixture.Selection.SetRoom(room.Id);
        var own = OwnText("короткое");
        fixture.SetupContext(room.Id, own);

        // Act
        var act = () => CreateCommand().ExecuteAsync(["1", "очень длинный текст сообщения"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*максимальную длину*");
        chatMessageService.Verify(s => s.EditTextMessageAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Служебные сообщения редактировать нельзя
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnNonEditableMessage()
    {
        var room = fixture.CreateRoom(online: true);
        fixture.SetupRooms(room);
        fixture.Selection.SetRoom(room.Id);
        var system = new SystemTextMessage { Content = "Комната создана" };
        fixture.SetupContext(room.Id, system);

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
        var roomId = Guid.NewGuid();
        fixture.Selection.SetRoom(roomId);
        fixture.SetupContext(roomId, OwnText("первое"));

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

        fixture.RoomFactory.Verify(f => f.GetOrCreateContext(It.IsAny<Guid>()), Times.Never);
        fixture.Console.Output.Should().Contain("Комната не выбрана");
    }

    /// <summary>
    /// Разрешение должно работать по номеру
    /// </summary>
    [Fact]
    public void ResolveMessageShouldReturnByIndex()
    {
        var m1 = new ChatTextMessage();
        var m2 = new ChatTextMessage();
        var context = fixture.SetupContext(Guid.NewGuid(), m1, m2);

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
        var context = fixture.SetupContext(Guid.NewGuid(), m1, m2);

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
        var context = fixture.SetupContext(Guid.NewGuid(), m1, m2);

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
        var context = fixture.SetupContext(Guid.NewGuid(), first, second);

        var act = () => EditCommand.ResolveMessage(context, "aaaa");

        act.Should().Throw<CliArgsException>().WithMessage("*Неоднозначный префикс*");
    }

    /// <summary>
    /// Неизвестная цель должна давать ошибку
    /// </summary>
    [Fact]
    public void ResolveMessageShouldFailOnUnknownTarget()
    {
        var context = fixture.SetupContext(Guid.NewGuid(), new ChatTextMessage());

        var act = () => EditCommand.ResolveMessage(context, "Ghost");

        act.Should().Throw<CliArgsException>().WithMessage("*Сообщение не найдено*");
    }

    /// <summary>
    /// Номер вне диапазона должен давать ошибку
    /// </summary>
    [Fact]
    public void ResolveMessageShouldFailOnOutOfRangeIndex()
    {
        var context = fixture.SetupContext(Guid.NewGuid(), new ChatTextMessage());

        var act = () => EditCommand.ResolveMessage(context, "99");

        act.Should().Throw<CliArgsException>().WithMessage("*Сообщение не найдено*");
    }
}
