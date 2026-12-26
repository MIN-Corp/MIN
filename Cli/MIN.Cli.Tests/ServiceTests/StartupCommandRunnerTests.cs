using FluentAssertions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Core.Services.Contracts.Interfaces.Persistence;
using MIN.Helpers.Contracts.Interfaces;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.ServiceTests;

/// <summary>
/// Тесты <see cref="StartupCommandRunner"/>
/// </summary>
public class StartupCommandRunnerTests
{
    private sealed class RecordingCommand : ICliCommand
    {
        public List<string[]> Calls { get; } = [];

        string ICliCommand.Name => "echo";

        string ICliCommand.Description => "тестовая команда";

        string? ICliCommand.Usage => null;

        Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
        {
            Calls.Add(args);
            return Task.CompletedTask;
        }
    }

    private sealed class ThrowingCommand : ICliCommand
    {
        string ICliCommand.Name => "boom";

        string ICliCommand.Description => "падающая команда";

        string? ICliCommand.Usage => null;

        Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
            => throw new InvalidOperationException("упс");
    }

    private static StartupCommandRunner CreateRunner(
        CommandRouter router,
        Mock<IRoomPersistenceService>? persistence = null)
    {
        persistence ??= new Mock<IRoomPersistenceService>();
        persistence.Setup(p => p.GetLoadedRoomsAsync()).ReturnsAsync([]);
        return new StartupCommandRunner(router, persistence.Object, new Mock<ILoggerProvider>().Object);
    }

    /// <summary>
    /// Заданная команда должна быть исполнена через роутер после загрузки комнат
    /// </summary>
    [Fact]
    public async Task ExecuteAsyncShouldRunStartupCommand()
    {
        var command = new RecordingCommand();
        var runner = CreateRunner(new CommandRouter([command], new FakeConsole()));

        await runner.ExecuteAsync("echo раз два", CancellationToken.None);

        command.Calls.Should().BeEquivalentTo([new[] { "раз", "два" }]);
    }

    /// <summary>
    /// Пустая команда не должна ничего исполнять
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ExecuteAsyncShouldDoNothingWhenCommandMissing(string? startup)
    {
        var command = new RecordingCommand();
        var runner = CreateRunner(new CommandRouter([command], new FakeConsole()));

        await runner.ExecuteAsync(startup, CancellationToken.None);

        command.Calls.Should().BeEmpty();
    }

    /// <summary>
    /// Ошибка команды не должна прерывать запуск: исключение глотается и логируется
    /// </summary>
    [Fact]
    public async Task ExecuteAsyncShouldSwallowCommandFailure()
    {
        var runner = CreateRunner(new CommandRouter([new ThrowingCommand()], new FakeConsole()));

        var act = () => runner.ExecuteAsync("boom", CancellationToken.None);

        await act.Should().NotThrowAsync();
    }
}
