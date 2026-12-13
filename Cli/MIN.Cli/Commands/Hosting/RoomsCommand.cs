using MIN.Cli.Contracts.Interfaces;
using MIN.Core.Entities;
using MIN.Core.Stores.Contracts.Interfaces;

namespace MIN.Cli.Commands.Hosting;

/// <summary>
/// Команда списка комнат: онлайн и сохранённых
/// </summary>
public class RoomsCommand : ICliCommand
{
    private readonly IRoomStore roomStore;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="RoomsCommand"/>
    /// </summary>
    public RoomsCommand(IRoomStore roomStore, IRoomSelection selection, IConsole console)
    {
        this.roomStore = roomStore;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "rooms";

    string ICliCommand.Description => "Показать комнаты: онлайн (*) и сохранённые";

    string? ICliCommand.Usage => null;

    Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        var rooms = OrderRooms(roomStore.GetAllRooms()).ToList();

        if (rooms.Count == 0)
        {
            console.WriteLine("Комнат нет. Запустите: host --name <имя>");
            return Task.CompletedTask;
        }

        for (var i = 0; i < rooms.Count; i++)
        {
            var room = rooms[i];
            var marker = room.IsOnline ? "*" : " ";
            var current = room.Id == selection.CurrentRoomId ? "  <-- текущая" : string.Empty;

            console.WriteLine($"{i + 1}. [{marker}] {room.Name} ({room.Id}) — {room.ParticipantCount} уч., {(room.IsOnline ? "онлайн" : "офлайн")}{current}");
        }

        console.WriteLine("Для выбора: use <номер|id>");
        return Task.CompletedTask;
    }

    /// <summary>
    /// Порядок списка: сначала онлайн, затем по имени; его же использует use
    /// </summary>
    internal static IEnumerable<Room> OrderRooms(IEnumerable<Room> rooms)  // ← Room: MIN.Core.Entities
    {
        return rooms
            .OrderBy(r => r.IsOnline ? 0 : 1)
            .ThenBy(r => r.Name, StringComparer.Ordinal);
    }
}
