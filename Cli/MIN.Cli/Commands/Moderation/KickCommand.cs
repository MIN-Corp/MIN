using MIN.Cli.Contracts.Attributes;
using MIN.Cli.Contracts.Interfaces;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Infrastructure.Services;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Interfaces.Helpers;
using MIN.Core.Stores.Contracts.Interfaces;

namespace MIN.Cli.Commands.Moderation;

/// <summary>
/// Команда исключения участника из текущей комнаты
/// </summary>
public class KickCommand : ICliCommand
{
    private readonly static string usage = CliArgsBinder.BuildUsage(typeof(KickArgs));
    private readonly IRoomService roomService;
    private readonly IRoomStore roomStore;
    private readonly IIdentityService identityService;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="KickCommand"/>
    /// </summary>
    public KickCommand(IRoomService roomService,
        IRoomStore roomStore,
        IIdentityService identityService,
        IRoomSelection selection,
        IConsole console)
    {
        this.roomService = roomService;
        this.roomStore = roomStore;
        this.identityService = identityService;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "kick";

    string ICliCommand.Description => "Исключить участника из текущей комнаты";

    string ICliCommand.Usage => usage;

    async Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        if (selection.CurrentRoomId is not { } roomId)
        {
            console.WriteLine("Комната не выбрана. Используйте `create`, `use <номер>` или `host`.");
            return;
        }

        if (!roomStore.TryGetRoom(roomId, out var room))
        {
            console.WriteLine("Комната не найдена.");
            return;
        }

        var a = CliArgsBinder.Bind<KickArgs>(args);
        var hostId = roomStore.GetRoomHostParticipantId(roomId);
        var participant = ParticipantsCommand.ResolveParticipant(room, hostId, a.Target);

        if (participant.Id == identityService.SelfParticipant.Id)
        {
            throw new CliArgsException("Нельзя применить это действие к себе");
        }

        await roomService.KickParticipantAsync(roomId, participant.Id, a.Reason ?? string.Empty, ct);
        console.WriteLine($"Участник \"{participant.Name}\" исключён из комнаты");
    }

    private sealed class KickArgs
    {
        /// <summary>
        /// Цель: номер из `participants`, Id или имя
        /// </summary>
        [CliPositional(0, Required = true, Meta = "номер|id|имя", Description = "Участник для исключения")]
        public string Target { get; init; } = null!;

        /// <summary>
        /// Причина исключения
        /// </summary>
        [CliOption("reason", Meta = "текст", Description = "Причина исключения")]
        public string? Reason { get; init; }
    }
}
