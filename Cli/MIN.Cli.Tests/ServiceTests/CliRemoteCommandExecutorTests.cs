using FluentAssertions;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Core.Services.Contracts.Interfaces.Roles;
using Xunit;

namespace MIN.Cli.Tests.ServiceTests;

/// <summary>
/// Тесты <see cref="CliRemoteCommandExecutor"/>
/// </summary>
public class CliRemoteCommandExecutorTests
{
    /// <summary>
    /// Вывод команды перехватывается и не попадает в консоль REPL
    /// </summary>
    [Fact]
    public async Task ExecuteShouldCaptureCommandOutput()
    {
        // Arrange
        var replConsole = new FakeConsole();
        var executor = CreateExecutor(replConsole, out _);

        // Act
        var output = await executor.ExecuteAsync("echo привет", Guid.NewGuid());

        // Assert
        output.Should().Contain("привет");
        replConsole.Output.Should().BeEmpty();
    }

    /// <summary>
    /// Выбранная комната подменяется на комнату команды и восстанавливается
    /// </summary>
    [Fact]
    public async Task ExecuteShouldUseCommandRoomAndRestoreSelection()
    {
        // Arrange
        var replConsole = new FakeConsole();
        var executor = CreateExecutor(replConsole, out var selection);
        var previousRoom = Guid.NewGuid();
        var commandRoom = Guid.NewGuid();
        selection.SetRoom(previousRoom);

        // Act
        var output = await executor.ExecuteAsync($"usecheck {commandRoom}", commandRoom);

        // Assert
        output.Should().Contain($"комната={commandRoom}");
        selection.CurrentRoomId.Should().Be(previousRoom);
    }

    /// <summary>
    /// Ошибки команды попадают в вывод, а не выбрасываются
    /// </summary>
    [Fact]
    public async Task ExecuteShouldCaptureCommandErrors()
    {
        // Arrange
        var replConsole = new FakeConsole();
        var executor = CreateExecutor(replConsole, out _);

        // Act
        var output = await executor.ExecuteAsync("fail", Guid.NewGuid());

        // Assert
        output.Should().Contain("Ошибка");
    }

    /// <summary>
    /// После восстановления пустой выбор остаётся пустым
    /// </summary>
    [Fact]
    public async Task ExecuteShouldRestoreEmptySelection()
    {
        // Arrange
        var replConsole = new FakeConsole();
        var executor = CreateExecutor(replConsole, out var selection);

        // Act
        await executor.ExecuteAsync("echo раз", Guid.NewGuid());

        // Assert
        selection.CurrentRoomId.Should().BeNull();
    }

    private static IRemoteCommandExecutor CreateExecutor(FakeConsole replConsole, out RoomSelection selection)
    {
        selection = new RoomSelection();
        var accessor = new ConsoleAccessor(replConsole);

        var router = new CommandRouter(
        [
            new TestEchoCommand(accessor),
            new TestFailCommand(),
            new TestUseCheckCommand(accessor, selection),
        ], accessor);

        return new CliRemoteCommandExecutor(router, accessor, selection);
    }

    internal sealed class TestEchoCommand(IConsole console) : ICliCommand
    {
        string ICliCommand.Name => "echo";

        string ICliCommand.Description => "Эхо";

        string? ICliCommand.Usage => null;

        Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
        {
            console.WriteLine(string.Join(' ', args));
            return Task.CompletedTask;
        }
    }

    internal sealed class TestFailCommand : ICliCommand
    {
        string ICliCommand.Name => "fail";

        string ICliCommand.Description => "Падение";

        string ICliCommand.Usage => "<слово>";

        Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
            => throw new CliArgsException("Что-то сломалось");
    }

    internal sealed class TestUseCheckCommand(IConsole console, IRoomSelection selection) : ICliCommand
    {
        string ICliCommand.Name => "usecheck";

        string ICliCommand.Description => "Проверка подмены комнаты";

        string? ICliCommand.Usage => null;

        Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
        {
            console.WriteLine($"комната={selection.CurrentRoomId}");
            return Task.CompletedTask;
        }
    }
}
