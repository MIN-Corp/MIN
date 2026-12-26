using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Models;
using MIN.FileTransfer.Messaging;

namespace MIN.Cli.Commands.Files;

/// <summary>
/// Команда списка файлов текущей комнаты
/// </summary>
public class FilesCommand : ICliCommand
{
    private readonly IRoomFactory roomFactory;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="FilesCommand"/>
    /// </summary>
    public FilesCommand(IRoomFactory roomFactory, IRoomSelection selection, IConsole console)
    {
        this.roomFactory = roomFactory;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "files";

    string ICliCommand.Description => "Показать файлы комнаты";

    string? ICliCommand.Usage => null;

    Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        if (selection.CurrentRoomId is not { } roomId)
        {
            console.WriteLine("Комната не выбрана. Используйте `create`, `use <номер>` или `host`.");
            return Task.CompletedTask;
        }

        var files = GetFiles(roomFactory.GetOrCreateContext(roomId));

        if (files.Count == 0)
        {
            console.WriteLine("Файлов в комнате нет.");
            return Task.CompletedTask;
        }

        for (var i = 0; i < files.Count; i++)
        {
            var file = files[i];
            var local = file.FilePath is not null
                ? $" локально: {file.FilePath}"
                : string.Empty;

            console.WriteLine($"{i + 1}. {file.FileName} ({CliFormat.FormatSize(file.FileSize)}) — от {file.SenderName}, {file.Timestamp:dd.MM HH:mm}{local}");
        }

        console.WriteLine("Для скачивания: download <номер|имя>");
        return Task.CompletedTask;
    }

    /// <summary>
    /// Файлы комнаты в хронологическом порядке; нумерацию используют download
    /// </summary>
    static internal IReadOnlyList<FileMetadataMessage> GetFiles(RoomContext context) =>
        context.Messages.GetHistory()
            .OfType<FileMetadataMessage>()
            .ToList();

    /// <summary>
    /// Разрешить цель по номеру из `files`, Id или точному имени
    /// </summary>
    static internal FileMetadataMessage ResolveFile(IReadOnlyList<FileMetadataMessage> files, string target)
    {
        if (Guid.TryParse(target, out var messageId))
        {
            return files.FirstOrDefault(f => f.Id == messageId)
                   ?? throw new CliArgsException($"Файл не найден: {target}");
        }

        if (int.TryParse(target, out var index) && index >= 1 && index <= files.Count)
        {
            return files[index - 1];
        }

        var matches = files
            .Where(f => f.FileName.Equals(target, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (matches.Count != 1)
        {
            throw new CliArgsException(matches.Count == 0
                ? $"Файл не найден: {target}"
                : $"Неоднозначное имя файла: {target}. Укажите номер");
        }

        return matches[0];
    }
}
