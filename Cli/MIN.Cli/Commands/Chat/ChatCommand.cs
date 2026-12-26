using MIN.Cli.Contracts.Attributes;
using MIN.Cli.Contracts.Interfaces;
using MIN.Chat.Messaging;
using MIN.Cli.Infrastructure.Services;
using MIN.Common.Core.Contracts.Interfaces;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.FileTransfer.Messaging;

namespace MIN.Cli.Commands.Chat;

/// <summary>
/// Команда просмотра последних сообщений текущей комнаты
/// </summary>
public class ChatCommand : ICliCommand
{
    private readonly IRoomFactory roomFactory;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ChatCommand"/>
    /// </summary>
    public ChatCommand(IRoomFactory roomFactory, IRoomSelection selection, IConsole console)
    {
        this.roomFactory = roomFactory;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "chat";

    string ICliCommand.Description => "Показать последние сообщения комнаты";

    string ICliCommand.Usage => "[N] --id";

    Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        if (selection.CurrentRoomId is not { } roomId)
        {
            console.WriteLine("Комната не выбрана. Используйте `create`, `use <номер>` или `host`.");
            return Task.CompletedTask;
        }

        var a = CliArgsBinder.Bind<ChatArgs>(args);
        var context = roomFactory.GetOrCreateContext(roomId);
        var messages = a.Count.HasValue
            ? context.Messages.GetRecentHistory(a.Count.Value)
            : context.Messages.GetRecentHistory();

        var index = 1;
        foreach (var message in messages)
        {
            console.WriteLine($"{index} - {FormatMessage(message, a.ShowIds)}");
            index++;
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Формат одной строки истории
    /// </summary>
    private static string FormatMessage(IMessage message, bool showIds)
    {
        var time = message.Timestamp.ToString("HH:mm");
        var id = showIds ? $" [{message.Id.ToString()[..8]}]" : string.Empty;

        return message switch
        {
            ChatTextMessage text => $"[{time}] {text.SenderName}: {text.Content}{id}",
            FileMetadataMessage file => $"[{time}] файл {file.FileName} ({CliFormat.FormatSize(file.FileSize)}) от {file.SenderName}{id}",
            IDescribable describable => $"[{time}] {describable.GetDescription()}{id}",
            _ => $"[{time}] ({message.TypeTag}){id}",
        };
    }
    private sealed class ChatArgs
    {
        /// <summary>
        /// Сколько последних сообщений показать
        /// </summary>
        [CliPositional(0, Meta = "N", Description = "Сколько последних сообщений показать")]
        public int? Count { get; init; }

        /// <summary>
        /// Показывать короткие Id сообщений
        /// </summary>
        [CliOption("id", Description = "Показывать короткие Id сообщений (для edit/delete)")]
        public bool ShowIds { get; init; }
    }
}
