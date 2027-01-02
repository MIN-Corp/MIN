using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Contracts.Attributes;
using MIN.Cli.Infrastructure.Services;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.FileTransfer.Services.Contracts.Interfaces;

namespace MIN.Cli.Commands.Files;

/// <summary>
/// Команда скачивания файла комнаты
/// </summary>
public class DownloadCommand : ICliCommand
{
    private readonly static string usage = CliArgsBinder.BuildUsage(typeof(DownloadArgs));
    private readonly IChatFileService chatFileService;
    private readonly IRoomFactory roomFactory;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="DownloadCommand"/>
    /// </summary>
    public DownloadCommand(IChatFileService chatFileService, IRoomFactory roomFactory, IRoomSelection selection, IConsole console)
    {
        this.chatFileService = chatFileService;
        this.roomFactory = roomFactory;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "download";

    string ICliCommand.Description => "Скачать файл комнаты на диск";

    string ICliCommand.Usage => usage;

    async Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        if (selection.CurrentRoomId is not { } roomId)
        {
            console.WriteLine("Комната не выбрана. Используйте `create`, `use <номер>` или `host`.");
            return;
        }

        var a = CliArgsBinder.Bind<DownloadArgs>(args);
        var files = FilesCommand.GetFiles(roomFactory.GetOrCreateContext(roomId));
        var file = FilesCommand.ResolveFile(files, a.Target);

        if (file.FilePath is not null)
        {
            console.WriteLine($"Файл \"{file.FileName}\" уже сохранён локально: {file.FilePath}");
            return;
        }

        await chatFileService.RequestFileDownloadAsync(roomId, file, ct);
        console.WriteLine($"Загрузка \"{file.FileName}\" ({CliFormat.FormatSize(file.FileSize)}) началась — прогресс в событиях передачи");
    }

    private sealed class DownloadArgs
    {
        /// <summary>
        /// Цель: номер из `files`, Id или имя
        /// </summary>
        [CliPositional(0, Required = true, Meta = "номер|id|имя", Description = "Файл для скачивания (см. `files`)")]
        public string Target { get; init; } = null!;
    }
}
