using MIN.Cli.Contracts.Attributes;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Core.Entities;
using MIN.Core.Stores.Contracts.Interfaces;

namespace MIN.Cli.Commands.Hosting;

/// <summary>
/// Команда выбора текущей комнаты
/// </summary>
public class UseCommand : ICliCommand
{
    private readonly IRoomStore roomStore;
    private readonly IRoomFactory roomFactory;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="UseCommand"/>
    /// </summary>
    public UseCommand(IRoomStore roomStore,
        IRoomFactory roomFactory,
        IRoomSelection selection,
        IConsole console)
    {
        this.roomStore = roomStore;
        this.roomFactory = roomFactory;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "use";

    string ICliCommand.Description => "Выбрать текущую комнату";

    string ICliCommand.Usage => "<номер|id|имя>";

    Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        var a = CliArgsBinder.Bind<UseArgs>(args);
        var rooms = RoomsCommand.OrderRooms(roomStore.GetAllRooms(), roomFactory).ToList();

        if (rooms.Count == 0)
        {
            console.WriteLine("Комнат нет. Запустите: create --name <имя>");
            return Task.CompletedTask;
        }

        Room? target;

        if (Guid.TryParse(a.Target, out var roomId))
        {
            target = rooms.FirstOrDefault(r => r.Id == roomId);
        }
        else if (int.TryParse(a.Target, out var index) && index >= 1 && index <= rooms.Count)
        {
            target = rooms[index - 1];
        }
        else
        {
            var matches = rooms
                .Where(r => r.Name.Equals(a.Target, StringComparison.OrdinalIgnoreCase))
                .ToList();
            target = matches.Count == 1 ? matches[0] : null;
        }

        if (target is null)
        {
            throw new CliArgsException($"Комната не найдена: {a.Target}");
        }

        selection.SetRoom(target.Id);
        console.WriteLine($"Текущая комната: {target.Name} ({target.Id}){(target.IsOnline ? string.Empty : " — офлайн")}");
        return Task.CompletedTask;
    }

    private sealed class UseArgs
    {
        /// <summary>
        /// Номер из `rooms`, Id комнаты или точное имя
        /// </summary>
        [CliPositional(0, Required = true, Description = "Номер из `rooms`, Id комнаты или имя")]
        public string Target { get; init; } = null!;
    }
}
