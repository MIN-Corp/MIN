using MIN.Core.Services.Contracts.Interfaces.Roles;

namespace MIN.Core.Services.Roles;

/// <summary>
/// Заглушка исполнителя команд для хостов без консоли
/// </summary>
public class DefaultRemoteCommandExecutor : IRemoteCommandExecutor
{
    Task<string> IRemoteCommandExecutor.ExecuteAsync(string commandLine, Guid roomId, CancellationToken cancellationToken)
        => Task.FromResult("Удалённое выполнение команд не поддерживается на этом хосте");
}
