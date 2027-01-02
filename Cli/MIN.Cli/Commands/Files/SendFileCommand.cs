using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.FileTransfer.Services.Contracts.Interfaces;

namespace MIN.Cli.Commands.Files;

/// <summary>
/// Команда отправки файла с диска в текущую комнату
/// </summary>
public class SendFileCommand : ICliCommand
{
    private readonly IChatFileService chatFileService;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="SendFileCommand"/>
    /// </summary>
    public SendFileCommand(IChatFileService chatFileService, IRoomSelection selection, IConsole console)
    {
        this.chatFileService = chatFileService;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "sendfile";

    string ICliCommand.Description => "Отправить файл с диска в комнату";

    string ICliCommand.Usage => "<путь> [подпись]";

    async Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        if (selection.CurrentRoomId is not { } roomId)
        {
            console.WriteLine("Комната не выбрана. Используйте `create`, `use <номер>` или `host`.");
            return;
        }

        if (args.Length == 0)
        {
            throw new CliArgsException("Ожидается путь к файлу: sendfile <путь> [подпись]");
        }

        var filePath = args[0];
        var caption = string.Join(' ', args.Skip(1));

        if (!File.Exists(filePath))
        {
            throw new CliArgsException($"Файл не найден: {filePath}");
        }

        var fileName = Path.GetFileName(filePath);
        await chatFileService.SendFileAsync(roomId, caption, fileName, filePath, cancellationToken: ct);
        console.WriteLine($"Файл \"{fileName}\" отправляется в комнату — прогресс в событиях передачи");
    }
}
