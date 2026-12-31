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
/// Команда выдачи роли администратора участнику комнаты
/// </summary>
public class GrantCommand : ICliCommand
{
    private readonly static string usage = CliArgsBinder.BuildUsage(typeof(GrantArgs));
    private readonly IRoleService roleService;
    private readonly IRoomStore roomStore;
    private readonly IRoomConnectionRegistry connectionRegistry;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="GrantCommand"/>
    /// </summary>
    public GrantCommand(IRoleService roleService,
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

    string ICliCommand.Name => "grant";

    string ICliCommand.Description => "Выдать роль администратора участнику комнаты";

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

        var a = CliArgsBinder.Bind<GrantArgs>(args);

        if (!string.Equals(a.Role, "admin", StringComparison.OrdinalIgnoreCase))
        {
            throw new CliArgsException("Доступна только роль admin");
        }

        var hostId = roomStore.GetRoomHostParticipantId(roomId);
        var participant = ParticipantsCommand.ResolveParticipant(room, hostId, a.Target);

        if (participant.Id == hostId)
        {
            throw new CliArgsException("Хост уже обладает полными правами");
        }

        var granted = await roleService.SetRoleAsync(roomId, participant.Id, ParticipantRole.Admin, ct);
        console.WriteLine(granted
            ? $"Участник \"{participant.Name}\" теперь администратор"
            : $"Не удалось выдать роль участнику \"{participant.Name}\"");
    }

    private sealed class GrantArgs
    {
        /// <summary>
        /// Цель: номер из `participants`, Id или имя
        /// </summary>
        [CliPositional(0, Required = true, Meta = "номер|id|имя", Description = "Участник для выдачи роли")]
        public string Target { get; init; } = null!;

        /// <summary>
        /// Роль для выдачи
        /// </summary>
        [CliPositional(1, Required = true, Meta = "роль", Description = "Роль (admin)")]
        public string Role { get; init; } = null!;
    }
}
