namespace MIN.Core.Services.Contracts.Interfaces.Roles;

/// <summary>
/// Исполнитель команд на стороне хоста
/// </summary>
/// <remarks>
/// Реализуется консольным хостом (MIN.Cli) поверх CommandRouter.
/// На хостах без реализации возвращается заглушка из "DefaultRemoteCommandExecutor"
/// </remarks>
public interface IRemoteCommandExecutor
{
    /// <summary>
    /// Выполнить командную строку в контексте указанной комнаты и вернуть её вывод
    /// </summary>
    Task<string> ExecuteAsync(string commandLine, Guid roomId, CancellationToken cancellationToken = default);
}
