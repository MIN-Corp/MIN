using FluentAssertions;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using Xunit;

namespace MIN.Cli.Tests.ServiceTests;

/// <summary>
/// Тесты <see cref="CommandRouter"/>
/// </summary>
public class CommandRouterTests
{
    private sealed class RecordingCommand(string name) : ICliCommand
    {
        public string? LastArgs { get; private set; }

        string ICliCommand.Name => name;

        string ICliCommand.Description => "тестовая команда";

        string? ICliCommand.Usage => null;

        Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
        {
            LastArgs = string.Join(' ', args);
            return Task.CompletedTask;
        }
    }

    private sealed class ThrowingCommand : ICliCommand
    {
        string ICliCommand.Name => "boom";

        string ICliCommand.Description => "бросает исключение";

        string? ICliCommand.Usage => null;

        Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
            => throw new InvalidOperationException("взрыв");
    }

    private sealed class BadArgsCommand : ICliCommand
    {
        string ICliCommand.Name => "bad";

        string ICliCommand.Description => "бросает CliArgsException";

        string ICliCommand.Usage => "[--x]";

        Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
            => throw new CliArgsException("плохие аргументы");
    }

    /// <summary>
    /// Маршрутизация должна находить команду без учёта регистра
    /// </summary>
    [Fact]
    public async Task ExecuteAsyncShouldDispatchCaseInsensitive()
    {
        var command = new RecordingCommand("host");
        var router = new CommandRouter([command], new FakeConsole());

        await router.ExecuteAsync("HOST Bob", CancellationToken.None);

        command.LastArgs.Should().Be("Bob");
    }

    /// <summary>
    /// Маршрутизация должна сообщать о неизвестной команде
    /// </summary>
    [Fact]
    public async Task ExecuteAsyncShouldPrintUnknownCommand()
    {
        var console = new FakeConsole();
        var router = new CommandRouter([], console);

        await router.ExecuteAsync("wat", CancellationToken.None);

        console.Output.Should().Contain("Неизвестная команда");
    }

    /// <summary>
    /// Маршрутизация должна печатать usage при ошибке аргументов
    /// </summary>
    [Fact]
    public async Task ExecuteAsyncShouldPrintUsageOnCliArgsException()
    {
        var console = new FakeConsole();
        var router = new CommandRouter([new BadArgsCommand()], console);

        await router.ExecuteAsync("bad", CancellationToken.None);

        console.Output.Should().Contain("плохие аргументы").And.Contain("Использование: bad [--x]");
    }

    /// <summary>
    /// Маршрутизация должна ловить исключения команды, не роняя цикл
    /// </summary>
    [Fact]
    public async Task ExecuteAsyncShouldCatchCommandException()
    {
        var console = new FakeConsole();
        var router = new CommandRouter([new ThrowingCommand()], console);

        await router.ExecuteAsync("boom", CancellationToken.None);

        console.Output.Should().Contain("взрыв");
    }

    /// <summary>
    /// Маршрутизация должна сообщать о дублирующихся именах команд
    /// </summary>
    [Fact]
    public void ConstructorShouldThrowOnDuplicateNames()
    {
        var act = () => new CommandRouter([new RecordingCommand("dup"), new RecordingCommand("DUP")], new FakeConsole());

        act.Should().Throw<InvalidOperationException>();
    }
}
