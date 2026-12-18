using System.Collections.Concurrent;
using System.Text;
using MIN.Cli.Contracts.Interfaces;

namespace MIN.Cli.Tests.Fixtures;

/// <summary>
/// Подставная консоль для тестов: ввод из очереди, вывод в буфер
/// </summary>
public sealed class FakeConsole : IConsole
{
    private readonly ConcurrentQueue<string> input;
    private readonly StringBuilder output = new();

    /// <summary>
    /// Создать консоль с заданными строками ввода
    /// </summary>
    public FakeConsole(params string[] inputLines)
    {
        input = new ConcurrentQueue<string>(inputLines);
    }

    /// <summary>
    /// Собранный вывод консоли
    /// </summary>
    public string Output
    {
        get
        {
            lock (output)
            {
                return output.ToString();
            }
        }
    }

    /// <inheritdoc cref="IConsole.Write" />
    public void Write(string value)
    {
        lock (output)
        {
            output.Append(value);
        }
    }

    /// <inheritdoc cref="IConsole.WriteLine" />
    public void WriteLine(string value)
    {
        Write(value + Environment.NewLine);
    }

    /// <inheritdoc cref="IConsole.ReadLine" />
    public string? ReadLine()
    {
        return input.TryDequeue(out var line) ? line : null;
    }
}
