using MIN.Cli.Contracts.Interfaces;
using MIN.Chat.Services.Contracts.Interfaces;

namespace MIN.Cli.Commands.Chat;

/// <summary>
/// Команда очистки истории сообщений текущей комнаты
/// </summary>
public class ClearChatCommand : ICliCommand
{
    private readonly IChatMessageService chatMessageService;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ClearChatCommand"/>
    /// </summary>
    public ClearChatCommand(IChatMessageService chatMessageService, IRoomSelection selection, IConsole console)
    {
        this.chatMessageService = chatMessageService;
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

        await chatMessageService.ClearMessageHistoryAsync(roomId, ct);
        console.WriteLine("История сообщений очищена");
    }
}
