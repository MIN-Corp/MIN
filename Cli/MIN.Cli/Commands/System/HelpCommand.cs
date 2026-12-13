using MIN.Cli.Contracts.Interfaces;

namespace MIN.Cli.Commands.System;

/// <summary>
/// Команда вывода списка команд
/// </summary>
public class HelpCommand : ICliCommand
{
    private readonly Func<IEnumerable<ICliCommand>> commandsSource;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="HelpCommand"/>
    /// </summary>
    public HelpCommand(Func<IEnumerable<ICliCommand>> commandsSource, IConsole console)
    {
        this.commandsSource = commandsSource;
        this.console = console;
    }

    string ICliCommand.Name => "help";

    string ICliCommand.Description => "Показать список команд";

    string? ICliCommand.Usage => null;

    Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        foreach (var command in commandsSource().OrderBy(c => c.Name, StringComparer.Ordinal))
        {
            console.WriteLine($"{command.Name,-10} {command.Description}");

            if (command.Usage is not null)
            {
                console.WriteLine($"{"",-10} {command.Name} {command.Usage}");
            }
        }

        return Task.CompletedTask;
    }
}
