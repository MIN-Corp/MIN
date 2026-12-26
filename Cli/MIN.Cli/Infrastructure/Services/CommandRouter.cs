using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;

namespace MIN.Cli.Infrastructure.Services;

/// <summary>
/// Маршрутизатор команд REPL
/// </summary>
public class CommandRouter
{
    private readonly Dictionary<string, ICliCommand> commands;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="CommandRouter"/>
    /// </summary>
    public CommandRouter(IEnumerable<ICliCommand> commands, IConsole console)
    {
        var cliCommands = commands as ICliCommand[] ?? commands.ToArray();
        var duplicates = cliCommands.GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Skip(1).Any())
            .Select(g => g.Key)
            .ToList();

        if (duplicates.Count > 0)
        {
            throw new InvalidOperationException($"Дублируются имена команд: {string.Join(", ", duplicates)}");
        }

        this.commands = cliCommands.ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);
        this.console = console;
    }

    /// <summary>
    /// Разобрать и исполнить введённую строку
    /// </summary>
    public async Task ExecuteAsync(string line, CancellationToken ct)
    {
        IReadOnlyList<string> tokens;

        try
        {
            tokens = CliTokenizer.Tokenize(line);
        }
        catch (CliArgsException ex)
        {
            console.WriteLine($"Ошибка: {ex.Message}");
            return;
        }

        if (tokens.Count == 0)
        {
            return;
        }

        if (!commands.TryGetValue(tokens[0], out var command))
        {
            console.WriteLine($"Неизвестная команда: {tokens[0]}. Введите `help`.");
            return;
        }

        try
        {
            await command.ExecuteAsync(tokens.Skip(1).ToArray(), ct);
        }
        catch (CliArgsException ex)
        {
            console.WriteLine($"Ошибка: {ex.Message}");

            if (command.Usage is not null)
            {
                console.WriteLine($"Использование: {command.Name} {command.Usage}");
            }
        }
        catch (Exception ex)
        {
            console.WriteLine($"Ошибка: {ex.Message}");
        }
    }
}
