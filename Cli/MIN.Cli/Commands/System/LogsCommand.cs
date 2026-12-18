using MIN.Cli.Contracts.Attributes;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Helpers.Contracts.Interfaces;

namespace MIN.Cli.Commands.System;

/// <summary>
/// Команда просмотра последних записей журнала
/// </summary>
public class LogsCommand : ICliCommand
{
    private const int DefaultCount = 20;
    private readonly ILoggerProvider logger;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="LogsCommand"/>
    /// </summary>
    public LogsCommand(ILoggerProvider logger, IConsole console)
    {
        this.logger = logger;
        this.console = console;
    }

    string ICliCommand.Name => "logs";

    string ICliCommand.Description => "Показать последние записи журнала движка";

    string ICliCommand.Usage => "[N]";

    Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        var a = CliArgsBinder.Bind<LogsArgs>(args);
        var count = a.Count ?? DefaultCount;
        var items = logger.GetRecentLogHistory(null, null).ToList();

        if (items.Count == 0)
        {
            console.WriteLine("Журнал пуст.");
            return Task.CompletedTask;
        }

        foreach (var item in items.TakeLast(count))
        {
            console.WriteLine(item.Message);
        }

        return Task.CompletedTask;
    }

    private sealed class LogsArgs
    {
        /// <summary>
        /// Сколько последних записей показать
        /// </summary>
        [CliPositional(0, Meta = "N", Description = "Сколько последних записей показать (по умолчанию 20)")]
        public int? Count { get; init; }
    }
}
