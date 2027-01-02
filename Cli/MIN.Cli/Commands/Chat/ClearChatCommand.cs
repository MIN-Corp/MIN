using MIN.Cli.Contracts.Interfaces;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Interfaces.Helpers;

namespace MIN.Cli.Commands.Chat;

/// <summary>
/// Команда очистки истории сообщений текущей комнаты
/// </summary>
public class ClearChatCommand : ICliCommand
{
    private readonly IMessageService messageService;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ClearChatCommand"/>
    /// </summary>
    public ClearChatCommand(IMessageService messageService, IRoomSelection selection, IConsole console)
    {
        this.messageService = messageService;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "clearchat";

    string ICliCommand.Description => "Очистить историю сообщений (у всех участников)";

    string? ICliCommand.Usage => null;

    async Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        if (selection.CurrentRoomId is not { } roomId)
        {
            console.WriteLine("Комната не выбрана. Используйте `create`, `use <номер>` или `host`.");
            return;
        }

        await messageService.ClearMessageHistoryAsync(roomId, ct);
        console.WriteLine("История сообщений очищена");
    }
}
