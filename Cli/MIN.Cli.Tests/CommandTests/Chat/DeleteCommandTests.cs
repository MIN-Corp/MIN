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
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Chat;

/// <summary>
/// Тесты <see cref="DeleteCommand"/>
/// </summary>
public class DeleteCommandTests
{
    private readonly CommandFixture fixture = new();
    private readonly Mock<IMessageService> chatMessageService = new();

    private ICliCommand CreateCommand() =>
        new DeleteCommand(chatMessageService.Object, fixture.RoomFactory.Object, fixture.Identity.Object, fixture.RoomStore.Object, fixture.Selection, fixture.Console);

    /// <summary>
    /// Удаление должно работать по номеру из `chat`
    /// </summary>
    [Fact]
    public async Task ExecuteShouldDeleteMessageByIndex()
    {
        var m1 = new ChatTextMessage { Content = "первое" };
        var m2 = new ChatTextMessage { Content = "второе" };
        var room = fixture.CreateRoom(online: true, hosted: true);
        fixture.SetupRooms(room);
        fixture.Selection.SetRoom(room.Id);
        fixture.SetupContext(room.Id, m1, m2);

        await CreateCommand().ExecuteAsync(["2"], CancellationToken.None);

        chatMessageService.Verify(s => s.DeleteMessageAsync(room.Id, m2.Id, It.IsAny<CancellationToken>()), Times.Once);
        fixture.Console.Output.Should().Contain("удалено");
    }

    /// <summary>
    /// Удаление должно работать по полному идентификатору
    /// </summary>
    [Fact]
    public async Task ExecuteShouldDeleteMessageById()
    {
        var m = new ChatTextMessage();
        var room = fixture.CreateRoom(online: true, hosted: true);
        fixture.SetupRooms(room);
        fixture.Selection.SetRoom(room.Id);
        fixture.SetupContext(room.Id, m);

        await CreateCommand().ExecuteAsync([m.Id.ToString()], CancellationToken.None);

        chatMessageService.Verify(s => s.DeleteMessageAsync(room.Id, m.Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Системные и служебные сообщения удалять нельзя
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnSystemMessage()
    {
        var system = new SystemTextMessage { Content = "Комната создана" };
        var roomId = Guid.NewGuid();
        fixture.Selection.SetRoom(roomId);
        fixture.SetupContext(roomId, system);
        fixture.SetupRooms(fixture.CreateRoom(online: true, hosted: true));

        // Act
        var act = () => CreateCommand().ExecuteAsync(["1"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*удалять нельзя*");
        chatMessageService.Verify(s => s.DeleteMessageAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Клиент не может удалять чужие сообщения
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnForeignMessageAsClient()
    {
        var foreign = new ChatTextMessage { Content = "чужое", SenderId = Guid.NewGuid() };
        var roomId = Guid.NewGuid();
        fixture.Selection.SetRoom(roomId);
        fixture.SetupContext(roomId, foreign);
        fixture.SetupRooms(fixture.CreateRoom(online: true, hosted: false));

        // Act
        var act = () => CreateCommand().ExecuteAsync(["1"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*отправителю или хосту*");
        chatMessageService.Verify(s => s.DeleteMessageAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Неизвестная цель должна давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnUnknownTarget()
    {
        var roomId = Guid.NewGuid();
        fixture.Selection.SetRoom(roomId);
        fixture.SetupContext(roomId, new ChatTextMessage());
        fixture.SetupRooms(fixture.CreateRoom());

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

        fixture.RoomFactory.Verify(f => f.GetOrCreateContext(It.IsAny<Guid>()), Times.Never);
        fixture.Console.Output.Should().Contain("Комната не выбрана");
    }
}
