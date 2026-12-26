using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Interfaces.Lifecycle;

namespace MIN.Cli.Commands.Hosting;

/// <summary>
/// Команда остановки текущей комнаты
/// </summary>
public class StopCommand : ICliCommand
{
    private readonly IRoomLifecycleManager lifecycle;
    private readonly IRoomStore roomStore;
    private readonly IIdentityService identityService;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="StopCommand"/>
    /// </summary>
    public StopCommand(IRoomLifecycleManager lifecycle,
        IRoomStore roomStore,
        IIdentityService identityService,
        IRoomSelection selection,
        IConsole console)
    {
        this.lifecycle = lifecycle;
        this.roomStore = roomStore;
        this.identityService = identityService;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "stop";

    string ICliCommand.Description => "Остановить текущую комнату (сохраняется в файл)";

    string? ICliCommand.Usage => null;

    async Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        if (selection.CurrentRoomId is not { } roomId)
        {
            console.WriteLine("Комната не выбрана. Используйте `create`, `use <номер>` или `host`.");
            return;
        }

        if (!roomStore.TryGetRoom(roomId, out var room))
        {
            console.WriteLine("Выбранная комната больше не существует.");
            selection.Clear();
            return;
        }

        var name = room.Name;

        if (roomStore.GetRoomHostParticipantId(room.Id) != identityService.SelfParticipant.Id)
        {
            throw new CliArgsException("Вы не являетесь хостом этой комнаты");
        }

        await lifecycle.StopHostingAsync(roomId);
        selection.Clear();

        console.WriteLine($"Комната \"{name}\" остановлена и сохранена");
    }
}
