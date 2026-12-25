using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Interfaces.Lifecycle;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Registries.Interfaces;

namespace MIN.Cli.Commands.Hosting;

/// <summary>
/// Команда отключения от клиентской комнаты
/// </summary>
public class LeaveCommand : ICliCommand
{
    private readonly IRoomLifecycleManager lifecycle;
    private readonly IRoomStore roomStore;
    private readonly IRoomConnectionRegistry registry;
    private readonly IRoomSelection selection;
    private readonly IIdentityService identityService;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="LeaveCommand"/>
    /// </summary>
    public LeaveCommand(IRoomLifecycleManager lifecycle, IRoomStore roomStore, IRoomConnectionRegistry registry, IRoomSelection selection, IIdentityService identityService, IConsole console)
    {
        this.lifecycle = lifecycle;
        this.roomStore = roomStore;
        this.registry = registry;
        this.selection = selection;
        this.identityService = identityService;
        this.console = console;
    }

    string ICliCommand.Name => "leave";

    string ICliCommand.Description => "Отключиться от клиентской комнаты (комната сохраняется)";

    string? ICliCommand.Usage => null;

    async Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        if (selection.CurrentRoomId is not { } roomId || !roomStore.TryGetRoom(roomId, out var room))
        {
            console.WriteLine("Комната не выбрана. Используйте `use <номер>` или `connect <ip:port>`.");
            return;
        }

        if (roomStore.GetRoomHostParticipantId(room.Id) == identityService.SelfParticipant.Id)
        {
            throw new CliArgsException("Хостовую комнату нужно останавливать через `stop`");
        }

        var connectionId = registry.TryGetClientConnectionIdByRoomId(room.Id, out var live)
            ? live
            : Guid.Empty;

        await lifecycle.DisconnectAsync(room.Id, connectionId);

        if (selection.CurrentRoomId == room.Id)
        {
            selection.Clear();
        }

        console.WriteLine($"Отключено от комнаты \"{room.Name}\"");
    }
}
