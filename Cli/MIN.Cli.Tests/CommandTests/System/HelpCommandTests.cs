using FluentAssertions;
using MIN.Cli.Commands.System;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Tests.Fixtures;
using Xunit;

namespace MIN.Cli.Tests.CommandTests;

/// <summary>
/// Тесты <see cref="HelpCommand"/>
/// </summary>
public class HelpCommandTests
{
    /// <summary>
    /// Help должен перечислять все команды и их usage
    /// </summary>
    [Fact]
    public void ExecuteShouldListAllCommands()
    {
        var console = new FakeConsole();
        var help = new HelpCommand(() => [], console);
        var stub = new StubCommand();
        var all = new HelpCommand(() => [help, stub, new ExitCommand(new CliLifetimeStub())], console);

        ((ICliCommand)all).ExecuteAsync([], CancellationToken.None);

        console.Output.Should().Contain("help").And.Contain("stub").And.Contain("exit").And.Contain("stub [--x]");
    }

    private sealed class StubCommand : ICliCommand
    {
        string ICliCommand.Name => "stub";

        string ICliCommand.Description => "заглушка";

        string ICliCommand.Usage => "[--x]";

        Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class CliLifetimeStub : ICliLifetime
    {
        public CancellationToken ReplToken => CancellationToken.None;

        public void RequestExit()
        {
        }
    }
}
