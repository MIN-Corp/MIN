using MIN.Cli.Contracts.Interfaces;

namespace MIN.Cli.Infrastructure.Services;

/// <summary>
/// Цикл чтения-исполнения команд консольного хоста
/// </summary>
public class ReplLoop
{
    private readonly CommandRouter router;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ReplLoop"/>
    /// </summary>
    public ReplLoop(CommandRouter router, IConsole console)
    {
        this.router = router;
        this.console = console;
    }

    /// <summary>
    /// Запустить цикл; возвращает код выхода
    /// </summary>
    public async Task<int> RunAsync(CancellationToken ct)
    {
        console.WriteLine("MIN CLI — введите `help` для списка команд, `exit` для выхода");
        while (!ct.IsCancellationRequested)
        {
            console.Write("min> ");
            var line = console.ReadLine();
            if (line is null)
            {
                break; // Ctrl+D / закрытие потока ввода
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            await router.ExecuteAsync(line, ct);
        }

        return 0;
    }
}
