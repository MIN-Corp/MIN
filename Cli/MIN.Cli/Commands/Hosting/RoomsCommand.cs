using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Core.Entities;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Interfaces;

namespace MIN.Cli.Commands.Hosting;

/// <summary>
/// Команда списка комнат: онлайн и сохранённых
/// </summary>
public class RoomsCommand : ICliCommand
{
    private readonly IRoomStore roomStore;
    private readonly IRoomFactory roomFactory;
    private readonly IIdentityService identityService;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="RoomsCommand"/>
    /// </summary>
    public RoomsCommand(IRoomStore roomStore,
        IRoomFactory roomFactory,
        IIdentityService identityService,
        IRoomSelection selection,
        IConsole console)
    {
        this.roomStore = roomStore;
        this.roomFactory = roomFactory;
        this.identityService = identityService;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "rooms";

    string ICliCommand.Description => "Показать комнаты: онлайн (*) и сохранённые";

    string? ICliCommand.Usage => null;

    Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        var rooms = OrderRooms(roomStore.GetAllRooms(), roomFactory).ToList();

        if (rooms.Count == 0)
        {
            console.WriteLine("Комнат нет. Запустите: create --name <имя>");
            return Task.CompletedTask;
        }

        for (var i = 0; i < rooms.Count; i++)
        {
            var room = rooms[i];
            var marker = room.IsOnline ? "*" : " ";
            var role = roomStore.GetRoomHostParticipantId(room.Id) == identityService.SelfParticipant.Id
                ? "вы хост"
                : "вы клиент";
            var current = room.Id == selection.CurrentRoomId ? "  <-- текущая" : string.Empty;

            var limit = room.MaximumParticipants > 0 ? $", лимит: {room.MaximumParticipants}" : string.Empty;

            console.WriteLine($"{i + 1}. [{marker}] {room.Name} ({room.Id}) — {room.OnlineParticipantsCount}/{room.ParticipantCount} уч.{limit}, {(room.IsOnline ? "онлайн" : "офлайн")}, {role}{current}");
        }

        console.WriteLine("Для выбора: use <номер|id>");
        return Task.CompletedTask;
    }

    /// <summary>
    /// Порядок списка: по времени последней активности, как в MainSideBarView; его же используют use и host
    /// </summary>
    static internal IEnumerable<Room> OrderRooms(IEnumerable<Room> rooms, IRoomFactory roomFactory) =>
        rooms
            .OrderByDescending(r => GetLastActivity(r, roomFactory))
            .ThenBy(r => r.Name, StringComparer.Ordinal);

    /// <summary>
    /// Время последней активности: timestamp последнего сообщения, иначе время создания комнаты
    /// </summary>
    static internal DateTime GetLastActivity(Room room, IRoomFactory roomFactory)
    {
        if (roomFactory.GetRoomContext(room.Id) is { } context)
        {
            return context.Messages.GetLastMessage()?.Timestamp ?? room.CreatedAt;
        }

        return room.CreatedAt;
    }

    /// <summary>
    /// Разрешить комнату по номеру из `rooms`, Id или точному имени
    /// </summary>
    static internal Room ResolveRoom(IRoomStore roomStore, IRoomFactory roomFactory, string target)
    {
        var rooms = OrderRooms(roomStore.GetAllRooms(), roomFactory).ToList();

        if (rooms.Count == 0)
        {
            throw new CliArgsException("Комнат нет. Запустите: create --name <имя>");
        }

        if (Guid.TryParse(target, out var roomId))
        {
            return rooms.FirstOrDefault(r => r.Id == roomId)
                   ?? throw new CliArgsException($"Комната не найдена: {target}");
        }

        if (int.TryParse(target, out var index) && index >= 1 && index <= rooms.Count)
        {
            return rooms[index - 1];
        }

        var matches = rooms
            .Where(r => r.Name.Equals(target, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (matches.Count != 1)
        {
            throw new CliArgsException(matches.Count == 0
                ? $"Комната не найдена: {target}"
                : $"Неоднозначное имя комнаты: {target}");
        }

        return matches[0];
    }
}
