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
    private readonly TestLoggerProvider logger = new();
    private readonly InMemoryEventBus bus;
    private readonly FakeConsole console = new();
    private readonly ConsoleEventPrinter printer;
    private readonly ICliCommand command;

    /// <summary>
    /// Создать окружение теста
    /// </summary>
    public ListenCommandTests()
    {
        bus = new InMemoryEventBus(logger);
        printer = new ConsoleEventPrinter(bus, console);
        command = new ListenCommand(printer, console);
    }

    /// <summary>
    /// Без аргументов должен выводиться текущий фильтр
    /// </summary>
    [Fact]
    public async Task ExecuteShouldShowCurrentFilter()
    {
        await command.ExecuteAsync([], CancellationToken.None);

        console.Output.Should().Contain("Текущий фильтр")
            .And.Contain("chat").And.Contain("participants").And.Contain("files")
            .And.Contain("errors").And.Contain("system");
    }

    /// <summary>
    /// Категории должны устанавливаться без учёта регистра
    /// </summary>
    [Fact]
    public async Task ExecuteShouldSetCategoriesCaseInsensitive()
    {
        await command.ExecuteAsync(["CHAT", "files"], CancellationToken.None);

        printer.GetCategories().Should().BeEquivalentTo([PrinterCategory.Chat, PrinterCategory.Files]);
        console.Output.Should().Contain("Фильтр событий");
    }

    /// <summary>
    /// `all` должен сбрасывать фильтр на все категории
    /// </summary>
    [Fact]
    public async Task ExecuteShouldResetOnAll()
    {
        await command.ExecuteAsync(["chat"], CancellationToken.None);

        await command.ExecuteAsync(["all"], CancellationToken.None);

        printer.GetCategories().Should().HaveCount(5);
        console.Output.Should().Contain("все категории");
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
