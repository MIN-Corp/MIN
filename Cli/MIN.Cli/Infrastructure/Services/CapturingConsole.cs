using System.Text;
using MIN.Cli.Contracts.Interfaces;

namespace MIN.Cli.Infrastructure.Services;

/// <summary>
/// Консоль-перехватчик: собирает вывод команды в буфер для отправки по сети.
/// Ввод запрещён - интерактивные команды недоступны удалённо
/// </summary>
public class CapturingConsole : IConsole
{
    private readonly StringBuilder buffer = new();

    /// <summary>
    /// Собранный вывод команды
    /// </summary>
    public string Output
    {
        get
        {
            lock (buffer)
            {
                return buffer.ToString();
            }
        }
    }

    /// <inheritdoc cref="IConsole.Write" />
    public void Write(string value)
    {
        lock (buffer)
        {
            buffer.Append(value);
        }
    }

    /// <inheritdoc cref="IConsole.WriteLine" />
    public void WriteLine(string value)
    {
        lock (buffer)
        {
            buffer.AppendLine(value);
        }
    }

    /// <inheritdoc cref="IConsole.ReadLine" />
    public string? ReadLine()
        => throw new NotSupportedException("Интерактивные команды недоступны при удалённом выполнении");
}
