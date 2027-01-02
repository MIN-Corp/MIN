using FluentAssertions;
using MIN.Cli.Commands.Settings;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Cli.Contracts.Interfaces;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Services.Contracts.Interfaces.Helpers;
using MIN.Core.Services.Contracts.Interfaces.Lifecycle;
using MIN.Core.Stores.Contracts.Interfaces;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Settings;

/// <summary>
/// Тесты <see cref="SetCommand"/>
/// </summary>
public class SetCommandTests
{
    private readonly Mock<IRoomService> chatRoomService = new();
    private readonly Mock<IRoomLifecycleManager> lifecycle = new();
    private readonly Mock<IRoomStore> roomStore = new();
    private readonly RoomSelection selection = new();
    private readonly FakeConsole console = new();

    private ICliCommand CreateCommand() => new SetCommand(chatRoomService.Object, lifecycle.Object, roomStore.Object, selection, console);

    private Room SetupRoom()
    {
        var room = new Room
        {
            Name = "MinChess",
            HasPassword = true,
            MaximumParticipants = 8,
            Limits = new RoomLimits { MaxHistoryMessages = 2000, CallsAllowed = true },
        };
        selection.SetRoom(room.Id);
        var current = room;
        roomStore.Setup(s => s.TryGetRoom(current.Id, out current)).Returns(true);
        return room;
    }

    /// <summary>
    /// Имя из нескольких слов должно собираться целиком
    /// </summary>
    [Fact]
    public async Task ExecuteShouldRenameRoomWithMultiWordName()
    {
        var room = SetupRoom();

        await CreateCommand().ExecuteAsync(["name", "Шахматы", "клуб"], CancellationToken.None);

        chatRoomService.Verify(s => s.SendUpdatedRoomInfoAsync(
            It.Is<RoomInfo>(ri => ri.Id == room.Id && ri.Name == "Шахматы клуб"),
            It.IsAny<IEnumerable<MIN.Core.Transport.Contracts.Interfaces.IEndpoint>>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Имя без значения должно давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnNameWithoutValue()
    {
        SetupRoom();

        // Act
        var act = () => CreateCommand().ExecuteAsync(["name"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*name*");
    }

    /// <summary>
    /// Лимит участников должен обновляться
    /// </summary>
    [Fact]
    public async Task ExecuteShouldSetMaxParticipants()
    {
        SetupRoom();

        await CreateCommand().ExecuteAsync(["max", "20"], CancellationToken.None);

        chatRoomService.Verify(s => s.SendUpdatedRoomInfoAsync(
            It.Is<RoomInfo>(ri => ri.MaximumParticipants == 20),
            It.IsAny<IEnumerable<MIN.Core.Transport.Contracts.Interfaces.IEndpoint>>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Нечисловой лимит участников должен отклоняться
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnNonNumberMax()
    {
        SetupRoom();

        // Act
        var act = () => CreateCommand().ExecuteAsync(["max", "abc"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*Ожидается*число*");
    }

    /// <summary>
    /// Пароль должен передаваться на установку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldSetPassword()
    {
        var room = SetupRoom();

        await CreateCommand().ExecuteAsync(["password", "qwer 123"], CancellationToken.None);

        lifecycle.Verify(s => s.UpdateRoomPasswordAsync(room.Id, "qwer 123", It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// `none` должен снимать пароль
    /// </summary>
    [Fact]
    public async Task ExecuteShouldClearPasswordOnNone()
    {
        var room = SetupRoom();

        await CreateCommand().ExecuteAsync(["password", "none"], CancellationToken.None);

        lifecycle.Verify(s => s.UpdateRoomPasswordAsync(room.Id, null, It.IsAny<CancellationToken>()), Times.Once);
        console.Output.Should().Contain("снят");
    }

    /// <summary>
    /// Числовой лимит должен обновляться с сохранением остальных
    /// </summary>
    [Fact]
    public async Task ExecuteShouldSetIntLimitPreservingOthers()
    {
        SetupRoom();

        await CreateCommand().ExecuteAsync(["limit", "history", "500"], CancellationToken.None);

        chatRoomService.Verify(s => s.SendUpdatedRoomInfoAsync(
            It.Is<RoomInfo>(ri => ri.Limits!.MaxHistoryMessages == 500 && ri.Limits!.CallsAllowed),
            It.IsAny<IEnumerable<MIN.Core.Transport.Contracts.Interfaces.IEndpoint>>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Логический лимит должен переключаться
    /// </summary>
    [Fact]
    public async Task ExecuteShouldSetBoolLimit()
    {
        SetupRoom();

        await CreateCommand().ExecuteAsync(["limit", "calls", "off"], CancellationToken.None);

        chatRoomService.Verify(s => s.SendUpdatedRoomInfoAsync(
            It.Is<RoomInfo>(ri => ri.Limits!.CallsAllowed == false),
            It.IsAny<IEnumerable<MIN.Core.Transport.Contracts.Interfaces.IEndpoint>>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Неизвестный ключ лимита должен давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnUnknownLimitKey()
    {
        SetupRoom();

        // Act
        var act = () => CreateCommand().ExecuteAsync(["limit", "wat", "1"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*Неизвестный ключ лимита*");
    }

    /// <summary>
    /// Неизвестный ключ настройки должен давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnUnknownKey()
    {
        SetupRoom();

        // Act
        var act = () => CreateCommand().ExecuteAsync(["wat"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*Ожидается ключ*");
    }

    /// <summary>
    /// Нулевой лимит участников должен означать отсутствие лимита
    /// </summary>
    [Fact]
    public async Task ExecuteShouldAcceptZeroMax()
    {
        SetupRoom();

        await CreateCommand().ExecuteAsync(["max", "0"], CancellationToken.None);

        chatRoomService.Verify(s => s.SendUpdatedRoomInfoAsync(
            It.Is<RoomInfo>(ri => ri.MaximumParticipants == 0),
            It.IsAny<IEnumerable<MIN.Core.Transport.Contracts.Interfaces.IEndpoint>>(),
            It.IsAny<CancellationToken>()), Times.Once);
        console.Output.Should().Contain("без лимита");
    }

    /// <summary>
    /// Отрицательный лимит участников должен отклоняться
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnNegativeMax()
    {
        SetupRoom();

        // Act
        var act = () => CreateCommand().ExecuteAsync(["max", "-1"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*без лимита*");
    }

    /// <summary>
    /// Без выбранной комнаты настройки не меняются
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHintWhenNoRoomSelected()
    {
        await CreateCommand().ExecuteAsync(["name", "x"], CancellationToken.None);

        chatRoomService.Verify(s => s.SendUpdatedRoomInfoAsync(It.IsAny<RoomInfo>(), It.IsAny<IEnumerable<MIN.Core.Transport.Contracts.Interfaces.IEndpoint>>(), It.IsAny<CancellationToken>()), Times.Never);
        lifecycle.Verify(s => s.UpdateRoomPasswordAsync(It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
        console.Output.Should().Contain("Комната не выбрана");
    }
}
