using FluentAssertions;
using MIN.Cli.Commands.System;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Tests.Fixtures;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Helpers.Contracts.Models;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.System;

/// <summary>
/// Тесты <see cref="LogsCommand"/>
/// </summary>
public class LogsCommandTests
{
    private readonly Mock<ILoggerProvider> logger = new();
    private readonly FakeConsole console = new();

    private ICliCommand CreateCommand() => new LogsCommand(logger.Object, console);

    private static List<LogItem> Logs(int count) =>
        Enumerable.Range(1, count).Select(i => new LogItem($"log entry {i}")).ToList();

    /// <summary>
    /// Должны выводиться последние N записей в хронологическом порядке
    /// </summary>
    [Fact]
    public async Task ExecuteShouldPrintLastNEntriesChronologically()
    {
        logger.Setup(s => s.GetRecentLogHistory(null, null)).Returns(Logs(30));

        await CreateCommand().ExecuteAsync(["5"], CancellationToken.None);

        console.Output.Should().Contain("log entry 26").And.Contain("log entry 30").And.NotContain("log entry 25");
        console.Output.IndexOf("log entry 26", StringComparison.Ordinal)
            .Should().BeLessThan(console.Output.IndexOf("log entry 30", StringComparison.Ordinal));
    }

    /// <summary>
    /// Без аргумента должны выводиться последние 20 записей
    /// </summary>
    [Fact]
    public async Task ExecuteShouldPrintDefaultTwentyEntries()
    {
        logger.Setup(s => s.GetRecentLogHistory(null, null)).Returns(Logs(25));

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        console.Output.Should().Contain("log entry 6").And.NotContain("log entry 5");
    }

    /// <summary>
    /// Пустой журнал должен сообщаться
    /// </summary>
    [Fact]
    public async Task ExecuteShouldShowEmptyMessage()
    {
        logger.Setup(s => s.GetRecentLogHistory(null, null)).Returns([]);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        console.Output.Should().Contain("Журнал пуст");
    }
}
