using MIN.Cli.Commands.Moderation;
using MIN.Cli.Contracts.Attributes;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Services.Contracts.Interfaces.Roles;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Registries.Interfaces;

namespace MIN.Cli.Commands.Roles;

/// <summary>
/// Команда отзыва роли администратора участника комнаты
/// </summary>
public class RevokeCommand : ICliCommand
{
    private readonly static string usage = CliArgsBinder.BuildUsage(typeof(RevokeArgs));
    private readonly IRoleService roleService;
    private readonly IRoomStore roomStore;
    private readonly IRoomConnectionRegistry connectionRegistry;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="RevokeCommand"/>
    /// </summary>
    public RevokeCommand(IRoleService roleService,
        IRoomStore roomStore,
        IRoomConnectionRegistry connectionRegistry,
        IRoomSelection selection,
        IConsole console)
    {
        this.roleService = roleService;
        this.roomStore = roomStore;
        this.connectionRegistry = connectionRegistry;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "revoke";

    string ICliCommand.Description => "Отозвать роль администратора участника комнаты";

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

        if (!connectionRegistry.IsHosting(roomId))
        {
            console.WriteLine("Вы не являетесь хостом этой комнаты.");
            return;
        }

        var a = CliArgsBinder.Bind<RevokeArgs>(args);
        var hostId = roomStore.GetRoomHostParticipantId(roomId);
        var participant = ParticipantsCommand.ResolveParticipant(room, hostId, a.Target);

        if (participant.Id == hostId)
        {
            throw new CliArgsException("Нельзя отозвать роль у хоста");
        }

        var revoked = await roleService.SetRoleAsync(roomId, participant.Id, ParticipantRole.Member, ct);
        console.WriteLine(revoked
            ? $"Участник \"{participant.Name}\" больше не администратор"
            : $"Не удалось отозвать роль у участника \"{participant.Name}\"");
    }

    private sealed class RevokeArgs
    {
        /// <summary>
        /// Цель: номер из `participants`, Id или имя
        /// </summary>
        [CliPositional(0, Required = true, Meta = "номер|id|имя", Description = "Участник для отзыва роли")]
        public string Target { get; init; } = null!;
    }
}
