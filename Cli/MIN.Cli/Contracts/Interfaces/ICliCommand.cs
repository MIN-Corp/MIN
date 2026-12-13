namespace MIN.Cli.Contracts.Interfaces;

/// <summary>
/// Команда REPL консольного хоста
/// </summary>
public interface ICliCommand
{
    /// <summary>
    /// Имя команды (первое слово ввода)
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Краткое описание для `help`
    /// </summary>
    string Description { get; }

    /// <summary>
    /// Строка использования аргументов (без имени команды); null, если аргументов нет
    /// </summary>
    string? Usage { get; }

    /// <summary>
    /// Исполнить команду с аргументами после имени
    /// </summary>
    Task ExecuteAsync(string[] args, CancellationToken ct);
}
