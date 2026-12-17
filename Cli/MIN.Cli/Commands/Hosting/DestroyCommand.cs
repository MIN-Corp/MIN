using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Core.Entities;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Interfaces.Lifecycle;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Registries.Interfaces;

namespace MIN.Cli.Commands.Hosting;

/// <summary>
/// Команда полного удаления комнаты вместе с файлом комнаты
/// </summary>
public class DestroyCommand : ICliCommand
{
    private readonly IRoomLifecycleManager lifecycle;
    private readonly IRoomStore roomStore;
    private readonly IRoomFactory roomFactory;
    private readonly IRoomConnectionRegistry registry;
    private readonly IRoomSelection selection;
    private readonly IIdentityService identityService;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="DestroyCommand"/>
    /// </summary>
    public DestroyCommand(IRoomLifecycleManager lifecycle, IRoomStore roomStore, IRoomFactory roomFactory, IRoomConnectionRegistry registry, IRoomSelection selection, IIdentityService identityService, IConsole console)
    {
        this.lifecycle = lifecycle;
        this.roomStore = roomStore;
        this.roomFactory = roomFactory;
        this.registry = registry;
        this.selection = selection;
        this.identityService = identityService;
        this.console = console;
    }

    string ICliCommand.Name => "destroy";

    string ICliCommand.Description => "Удалить комнату полностью";

    string? ICliCommand.Usage => "[<номер|id|имя>]";

    async Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        Room room;

        if (args.Length == 0)
        {
            if (selection.CurrentRoomId is not { } roomId || !roomStore.TryGetRoom(roomId, out room!))
            {
                console.WriteLine("Комната не выбрана. Укажите цель: destroy <номер|id|имя>");
                return;
            }
        }
        else
        {
            room = RoomsCommand.ResolveRoom(roomStore, roomFactory, args[0]);
        }

        var isHost = roomStore.GetRoomHostParticipantId(room.Id) == identityService.SelfParticipant.Id;

        if (isHost)
        {
            // Работает и для онлайн, и для офлайн комнаты: движок делает полный teardown
            // и публикует RoomDestroyedEvent, по которому persistence удаляет .mr файл
            await lifecycle.ForgetHostingAsync(room.Id);
        }
        else
        {
            var connectionId = registry.TryGetClientConnectionIdByRoomId(room.Id, out var live)
                ? live
                : Guid.Empty;

            await lifecycle.ForgetRoomAsync(room.Id, connectionId);
        }

        if (selection.CurrentRoomId == room.Id)
        {
            selection.Clear();
        }

        console.WriteLine($"Комната \"{room.Name}\" уничтожена, файл комнаты удалён");
    }
}
