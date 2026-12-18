using MIN.Cli.Contracts.Interfaces;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Cli.Contracts.Exceptions;

namespace MIN.Cli.Commands.Chat;

/// <summary>
/// Команда отправки сообщения в текущую комнату
/// </summary>
public class SayCommand : ICliCommand
{
    private readonly IChatTextService chatTextService;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="SayCommand"/>
    /// </summary>
    public SayCommand(IChatTextService chatTextService, IRoomSelection selection, IConsole console)
    {
        this.chatTextService = chatTextService;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "say";

    string ICliCommand.Description => "Отправить сообщение в текущую комнату";

    string? ICliCommand.Usage => "<текст>";

    async Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        if (selection.CurrentRoomId is not { } roomId)
        {
            console.WriteLine("Комната не выбрана. Используйте `create`, `use <номер>` или `host`.");
            return;
        }

        var content = string.Join(' ', args);

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new CliArgsException("Ожидается текст сообщения");
        }

        await chatTextService.SendTextMessageAsync(roomId, content, cancellationToken: ct);
    }
}
