namespace MIN.Cli.Contracts.Interfaces;

/// <summary>
/// Управление жизненным циклом консольного хоста
/// </summary>
public interface ICliLifetime
{
    /// <summary>
    /// Токен отмены цикла REPL
    /// </summary>
    CancellationToken ReplToken { get; }

    /// <summary>
    /// Запросить завершение работы: отменяет токен REPL, после чего Program останавливает сервисы
    /// </summary>
    void RequestExit();
}
