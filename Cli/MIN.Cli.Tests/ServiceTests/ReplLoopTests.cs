using FluentAssertions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using Xunit;

namespace MIN.Cli.Tests.ServiceTests;

/// <summary>
/// Тесты <see cref="ReplLoop"/>
/// </summary>
public class ReplLoopTests
{
    private sealed class RecordingCommand : ICliCommand
    {
        public List<string> Lines { get; } = [];

        string ICliCommand.Name => "say";

        string ICliCommand.Description => "тестовая команда";

        string? ICliCommand.Usage => null;

        Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
        {
            Lines.Add(string.Join(' ', args));
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// Цикл должен обрабатывать каждую строку до конца ввода
    /// </summary>
    [Fact]
    public async Task RunAsyncShouldProcessEveryLineUntilInputEnds()
    {
        var command = new RecordingCommand();
        var router = new CommandRouter([command], new FakeConsole());
        var console = new FakeConsole("say раз", "", "say два");
        var repl = new ReplLoop(router, console);

        var exitCode = await repl.RunAsync(CancellationToken.None);

        exitCode.Should().Be(0);
        command.Lines.Should().BeEquivalentTo(["раз", "два"]);
    }

    /// <summary>
    /// Цикл должен завершаться по отмене токена
    /// </summary>
    [Fact]
    public async Task RunAsyncShouldStopOnCancelledToken()
    {
        var router = new CommandRouter([], new FakeConsole());
        var repl = new ReplLoop(router, new FakeConsole("say раз", "say два"));

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var exitCode = await repl.RunAsync(cts.Token);

        exitCode.Should().Be(0);
    }
}
