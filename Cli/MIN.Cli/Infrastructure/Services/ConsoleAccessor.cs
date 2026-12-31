using MIN.Cli.Contracts.Interfaces;

namespace MIN.Cli.Infrastructure.Services;

/// <summary>
/// Прокси-консоль REPL: перенаправляет вывод в текущую консоль.
/// По умолчанию это консоль REPL, при удалённом выполнении команды - перехватчик
/// </summary>
public class ConsoleAccessor : IConsole
{
    private readonly IConsole fallback;
    private readonly AsyncLocal<IConsole?> ambient = new();

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ConsoleAccessor"/>
    /// </summary>
    /// <param name="fallback">Консоль REPL по умолчанию</param>
    public ConsoleAccessor(IConsole fallback)
    {
        this.fallback = fallback;
    }

    /// <summary>
    /// Подменить консоль в текущем асинхронном потоке до освобождения области
    /// </summary>
    public IDisposable Push(IConsole console)
    {
        ambient.Value = console;
        return new PopScope(this);
    }

    /// <inheritdoc cref="IConsole.Write" />
    public void Write(string value) => Current.Write(value);

    /// <inheritdoc cref="IConsole.WriteLine" />
    public void WriteLine(string value) => Current.WriteLine(value);

    /// <inheritdoc cref="IConsole.ReadLine" />
    public string? ReadLine() => Current.ReadLine();

    private IConsole Current => ambient.Value ?? fallback;

    private sealed class PopScope(ConsoleAccessor owner) : IDisposable
    {
        /// <inheritdoc cref="IDisposable.Dispose" />
        public void Dispose() => owner.ambient.Value = null;
    }
}
