using FluentAssertions;
using MIN.Cli.Infrastructure.Services;
using MIN.Tests.Common;
using Xunit;

namespace MIN.Cli.Tests.ServiceTests;

/// <summary>
/// Тесты <see cref="FileInputHistory"/>
/// </summary>
public class FileInputHistoryTests : IDisposable
{
    private readonly TestAppDataProvider appData = new();
    private readonly TestLoggerProvider logger = new();

    /// <inheritdoc cref="IDisposable.Dispose" />
    public void Dispose()
    {
        appData.Dispose();
    }

    /// <summary>
    /// Добавление должно сохранять строку в файл
    /// </summary>
    [Fact]
    public void AddShouldAppendLineToFile()
    {
        var history = new FileInputHistory(appData, logger);

        history.Add("host --name MinChess --max 8");

        history.Entries.Should().Contain("host --name MinChess --max 8");
        File.ReadAllText(Path.Combine(appData.SharedDirectory, "cli", "input-history.txt"))
            .Should().Contain("host --name MinChess --max 8");
    }

    /// <summary>
    /// Добавление должно пропускать пустые строки
    /// </summary>
    [Fact]
    public void AddShouldSkipEmptyLines()
    {
        var history = new FileInputHistory(appData, logger);

        history.Add("   ");

        history.Entries.Should().BeEmpty();
    }

    /// <summary>
    /// Добавление должно пропускать дубликаты подряд
    /// </summary>
    [Fact]
    public void AddShouldSkipConsecutiveDuplicate()
    {
        var history = new FileInputHistory(appData, logger);

        history.Add("participants");
        history.Add("participants");

        history.Entries.Should().ContainSingle().Which.Should().Be("participants");
    }

    /// <summary>
    /// История должна восстанавливаться между сессиями
    /// </summary>
    [Fact]
    public void HistoryShouldPersistAcrossSessions()
    {
        new FileInputHistory(appData, logger).Add("host --name MinChess --max 8");

        var reloaded = new FileInputHistory(appData, logger);

        reloaded.Entries.Should().Contain("host --name MinChess --max 8");
    }

    /// <summary>
    /// История должна ограничиваться максимальным числом записей
    /// </summary>
    [Fact]
    public void EntriesShouldCapAtMaxSize()
    {
        var history = new FileInputHistory(appData, logger);

        for (var i = 0; i < 510; i++)
        {
            history.Add($"cmd {i}");
        }

        history.Entries.Should().HaveCount(500);
        history.Entries[0].Should().Be("cmd 10");
    }
}
