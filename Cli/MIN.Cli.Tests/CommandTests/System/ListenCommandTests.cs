using FluentAssertions;
using MIN.Cli.Commands.System;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Enums;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Core.Events.Services;
using MIN.Tests.Common;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.System;

/// <summary>
/// Тесты <see cref="ListenCommand"/>
/// </summary>
public class ListenCommandTests : IDisposable
{
    private readonly CommandFixture fixture = new();
    private readonly TestLoggerProvider logger = new();
    private readonly InMemoryEventBus bus;
    private readonly ConsoleEventPrinter printer;
    private readonly ICliCommand command;

    /// <summary>
    /// Создать окружение теста
    /// </summary>
    public ListenCommandTests()
    {
        bus = new InMemoryEventBus(logger);
        printer = new ConsoleEventPrinter(bus, fixture.RoomStore.Object, fixture.Console);
        command = new ListenCommand(printer, fixture.Console, fixture.RoomStore.Object, fixture.RoomFactory.Object);
    }

    /// <summary>
    /// Без аргументов должен выводиться текущий фильтр
    /// </summary>
    [Fact]
    public async Task ExecuteShouldShowCurrentFilter()
    {
        await command.ExecuteAsync([], CancellationToken.None);

        fixture.Console.Output.Should().Contain("Фильтр:")
            .And.Contain("chat").And.Contain("participants").And.Contain("files")
            .And.Contain("errors").And.Contain("system")
            .And.Contain("комнаты: все");
    }

    /// <summary>
    /// Категории должны устанавливаться без учёта регистра
    /// </summary>
    [Fact]
    public async Task ExecuteShouldSetCategoriesCaseInsensitive()
    {
        await command.ExecuteAsync(["CHAT", "files"], CancellationToken.None);

        printer.GetCategories().Should().BeEquivalentTo([PrinterCategory.Chat, PrinterCategory.Files]);
    }

    /// <summary>
    /// `all` должен сбрасывать категории на полный набор
    /// </summary>
    [Fact]
    public async Task ExecuteShouldResetOnAll()
    {
        await command.ExecuteAsync(["chat"], CancellationToken.None);

        await command.ExecuteAsync(["all"], CancellationToken.None);

        printer.GetCategories().Should().HaveCount(5);
    }

    /// <summary>
    /// Фильтр комнаты должен устанавливаться по номеру
    /// </summary>
    [Fact]
    public async Task ExecuteShouldSetRoomFilterByIndex()
    {
        var room = fixture.CreateRoom("MinChess", online: true);
        fixture.SetupRooms(room);

        await command.ExecuteAsync(["--room", "1"], CancellationToken.None);

        printer.GetRoomFilter().Should().Be(room.Id);
        fixture.Console.Output.Should().Contain("комната: MinChess");
    }

    /// <summary>
    /// `-room all` должен снимать фильтр комнаты
    /// </summary>
    [Fact]
    public async Task ExecuteShouldClearRoomFilterOnAllRoom()
    {
        var room = fixture.CreateRoom("MinChess", online: true);
        fixture.SetupRooms(room);
        await command.ExecuteAsync(["--room", "1"], CancellationToken.None);

        await command.ExecuteAsync(["--room", "all"], CancellationToken.None);

        printer.GetRoomFilter().Should().BeNull();
        fixture.Console.Output.Should().Contain("комнаты: все");
    }

    /// <summary>
    /// Неизвестная комната должна давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnUnknownRoom()
    {
        fixture.SetupRooms(fixture.CreateRoom("MinChess"));

        // Act
        var act = () => command.ExecuteAsync(["--room", "Ghost"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*Комната не найдена*");
        printer.GetRoomFilter().Should().BeNull();
    }

    /// <summary>
    /// `-room` без значения должен давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnRoomWithoutValue()
    {
        // Act
        var act = () => command.ExecuteAsync(["--room"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*Ожидается комната*");
    }

    /// <summary>
    /// Неизвестная категория должна давать ошибку без изменения фильтра
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnUnknownCategory()
    {
        // Act
        var act = () => command.ExecuteAsync(["wat"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*Неизвестная категория*");
        printer.GetCategories().Should().HaveCount(5);
    }

    /// <inheritdoc cref="IDisposable.Dispose" />
    public void Dispose()
    {
        bus.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
