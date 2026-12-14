using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Contracts.Enums;
using MIN.Cli.Infrastructure.Services;

namespace MIN.Cli.Commands.System;

/// <summary>
/// Команда настройки фильтра событий в консоли
/// </summary>
public class ListenCommand : ICliCommand
{
    private readonly static string categoryNames = string.Join(", ", Enum.GetNames<PrinterCategory>().Select(n => n.ToLowerInvariant()));
    private readonly ConsoleEventPrinter printer;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ListenCommand"/>
    /// </summary>
    public ListenCommand(ConsoleEventPrinter printer, IConsole console)
    {
        this.printer = printer;
        this.console = console;
    }

    string ICliCommand.Name => "listen";

    string ICliCommand.Description => "Фильтр вывода событий (ошибки выводятся всегда)";

    string ICliCommand.Usage => "[all|<категория>...]";

    Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        switch (args.Length)
        {
            case 0:
                console.WriteLine($"Текущий фильтр: {string.Join(", ", printer.GetCategories().Select(c => c.ToString().ToLowerInvariant()))}");
                return Task.CompletedTask;
            case 1 when args[0].Equals("all", StringComparison.OrdinalIgnoreCase):
                printer.SetCategories(Enum.GetValues<PrinterCategory>());
                console.WriteLine("Фильтр сброшен: все категории");
                return Task.CompletedTask;
        }

        var categories = args.Select(ParseCategory).Distinct().ToList();
        printer.SetCategories(categories);
        console.WriteLine($"Фильтр событий: {string.Join(", ", categories.Select(c => c.ToString().ToLowerInvariant()))}");
        return Task.CompletedTask;
    }

    /// <summary>
    /// Разобрать категорию по имени
    /// </summary>
    private static PrinterCategory ParseCategory(string value)
        => Enum.TryParse<PrinterCategory>(value, ignoreCase: true, out var parsed)
            ? parsed
            : throw new CliArgsException($"Неизвестная категория: {value}. Доступно: {categoryNames}");
}
