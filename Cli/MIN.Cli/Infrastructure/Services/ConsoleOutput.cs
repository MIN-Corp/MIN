using MIN.Cli.Contracts.Interfaces;

namespace MIN.Cli.Infrastructure.Services;

/// <summary>
/// Консольный вывод с блокировкой: события шины и REPL печатают из разных потоков
/// </summary>
public class ConsoleOutput : IConsole
{
    private readonly object syncRoot = new();
    private readonly HistoryLineReader lineReader;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ConsoleOutput"/>
    /// </summary>
    public ConsoleOutput(IInputHistory history, ICliLifetime lifetime)
    {
        lineReader = new HistoryLineReader(history, lifetime);
    }

    /// <inheritdoc cref="IConsole.Write" />
    public void Write(string value)
    {
        lock (syncRoot)
        {
            System.Console.Write(value);
        }
    }

    /// <inheritdoc cref="IConsole.WriteLine" />
    public void WriteLine(string value)
    {
        lock (syncRoot)
        {
            System.Console.WriteLine(value);
        }
    }

    /// <inheritdoc cref="IConsole.ReadLine" />
    public string? ReadLine() => lineReader.Read();
}
