using MIN.Cli.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Interfaces.Roles;

namespace MIN.Cli.Infrastructure.Services;

/// <summary>
/// Исполнитель удалённых команд администратора поверх маршрутизатора REPL:
/// выполняет команду в контексте комнаты администратора и собирает вывод
/// </summary>
public class CliRemoteCommandExecutor : IRemoteCommandExecutor
{
    private readonly CommandRouter commandRouter;
    private readonly ConsoleAccessor consoleAccessor;
    private readonly IRoomSelection selection;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="CliRemoteCommandExecutor"/>
    /// </summary>
    public CliRemoteCommandExecutor(CommandRouter commandRouter, ConsoleAccessor consoleAccessor, IRoomSelection selection)
    {
        this.commandRouter = commandRouter;
        this.consoleAccessor = consoleAccessor;
        this.selection = selection;
    }

    async Task<string> IRemoteCommandExecutor.ExecuteAsync(string commandLine, Guid roomId, CancellationToken cancellationToken)
    {
        var capturing = new CapturingConsole();
        var previousRoomId = selection.CurrentRoomId;

        selection.SetRoom(roomId);

        using (consoleAccessor.Push(capturing))
        {
            try
            {
                await commandRouter.ExecuteAsync(commandLine, cancellationToken);
            }
            finally
            {
                if (previousRoomId is { } previous)
                {
                    selection.SetRoom(previous);
                }
                else
                {
                    selection.Clear();
                }
            }
        }

        return capturing.Output;
    }
}
