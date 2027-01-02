using MIN.Cli.Contracts.Interfaces;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Cli.Contracts.Attributes;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Infrastructure.Services;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Services.Contracts.Interfaces.Helpers;
using MIN.Core.Stores.Contracts.Interfaces;

namespace MIN.Cli.Commands.Chat;

/// <summary>
/// Команда удаления сообщения
/// </summary>
public class DeleteCommand : ICliCommand
{
    private readonly static HashSet<MessageTypeTag> deletableTags =
        [MessageTypeTag.ChatTextMessage, MessageTypeTag.FileMetadata, MessageTypeTag.SessionReady];

    private readonly static string usage = CliArgsBinder.BuildUsage(typeof(DeleteArgs));
    private readonly IMessageService messageService;
    private readonly IRoomFactory roomFactory;
    private readonly IIdentityService identityService;
    private readonly IRoomStore roomStore;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="DeleteCommand"/>
    /// </summary>
    public DeleteCommand(IMessageService messageService,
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

    string ICliCommand.Name => "delete";

    string ICliCommand.Description => "Удалить сообщение";

    string ICliCommand.Usage => usage;

    async Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        if (selection.CurrentRoomId is not { } roomId)
        {
            console.WriteLine("Комната не выбрана. Используйте `create`, `use <номер>` или `host`.");
            return;
        }

        var a = CliArgsBinder.Bind<DeleteArgs>(args);
        var message = EditCommand.ResolveMessage(roomFactory.GetOrCreateContext(roomId), a.Target);

        if (!deletableTags.Contains(message.TypeTag))
        {
            throw new CliArgsException("Системные и служебные сообщения удалять нельзя");
        }

        var isHost = roomStore.GetRoomHostParticipantId(roomId) == identityService.SelfParticipant.Id;

        if (!isHost && message.SenderId != identityService.SelfParticipant.Id)
        {
            throw new CliArgsException("Сообщение можно удалить только отправителю или хосту комнаты");
        }

        await messageService.DeleteMessageAsync(roomId, message.Id, ct);
        console.WriteLine("Сообщение удалено");
    }

    private sealed class DeleteArgs
    {
        /// <summary>
        /// Цель: номер из `chat` или Id сообщения
        /// </summary>
        [CliPositional(0, Required = true, Meta = "номер|id", Description = "Сообщение для удаления (см. `chat`)")]
        public string Target { get; init; } = null!;
    }
}
