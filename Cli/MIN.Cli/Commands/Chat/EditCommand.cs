using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Chat.Messaging;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Interfaces.Helpers;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Models;
using MIN.FileTransfer.Messaging;

namespace MIN.Cli.Commands.Chat;

/// <summary>
/// Команда редактирования своего текстового сообщения
/// </summary>
public class EditCommand : ICliCommand
{
    private readonly IMessageService messageService;
    private readonly IRoomFactory roomFactory;
    private readonly IIdentityService identityService;
    private readonly IRoomStore roomStore;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="EditCommand"/>
    /// </summary>
    public EditCommand(IMessageService messageService,
        IRoomFactory roomFactory,
        IIdentityService identityService,
        IRoomStore roomStore,
        IRoomSelection selection,
        IConsole console)
    {
        this.messageService = messageService;
        this.roomFactory = roomFactory;
        this.identityService = identityService;
        this.roomStore = roomStore;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "edit";

    string ICliCommand.Description => "Редактировать текстовое сообщение";

    string ICliCommand.Usage => "<номер|id> <новый текст>";

    async Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        if (selection.CurrentRoomId is not { } roomId)
        {
            console.WriteLine("Комната не выбрана. Используйте `create`, `use <номер>` или `host`.");
            return;
        }

        if (args.Length < 2)
        {
            throw new CliArgsException("Ожидается цель и новый текст: edit <номер|id> <текст>");
        }

        var context = roomFactory.GetOrCreateContext(roomId);
        var message = ResolveMessage(context, args[0]);
        var newContent = string.Join(' ', args[1..]);

        if (message is not ChatTextMessage && message is not FileMetadataMessage)
        {
            throw new CliArgsException("Редактировать можно только текстовые сообщения");
        }

        if (message.SenderId != identityService.SelfParticipant.Id)
        {
            throw new CliArgsException("Сообщение, которое вы хотели отредактировать, было отправлено не вами");
        }

        var maxLength = roomStore.TryGetRoom(roomId, out var room) ? room.Limits?.MaxMessageLength ?? 0 : 0;

        if (maxLength > 0 && newContent.Length > maxLength)
        {
            throw new CliArgsException($"Сообщение превышает максимальную длину {maxLength} символов");
        }

        await messageService.EditTextMessageAsync(roomId, message.Id, newContent, ct);
        console.WriteLine("Сообщение обновлено");
    }

    /// <summary>
    /// Последние сообщения комнаты; нумерация совпадает с порядком вывода `chat`
    /// </summary>
    static internal IReadOnlyList<IMessage> GetRecentMessages(RoomContext context) =>
        context.Messages.GetRecentHistory().ToList();

    /// <summary>
    /// Разрешить сообщение по номеру из `chat`, полному Id или уникальному префиксу Id
    /// </summary>
    static internal IMessage ResolveMessage(RoomContext context, string target)
    {
        var messages = GetRecentMessages(context);

        if (Guid.TryParse(target, out var messageId))
        {
            return messages.FirstOrDefault(m => m.Id == messageId)
                   ?? throw new CliArgsException($"Сообщение не найдено: {target}");
        }

        if (int.TryParse(target, out var index) && index >= 1 && index <= messages.Count)
        {
            return messages[index - 1];
        }

        var matches = messages
            .Where(m => m.Id.ToString().StartsWith(target, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (matches.Count != 1)
        {
            throw new CliArgsException(matches.Count == 0
                ? $"Сообщение не найдено: {target}"
                : $"Неоднозначный префикс Id: {target}. Укажите больше символов или номер");
        }

        return matches[0];
    }
}
