using MIN.Cli.Commands.Hosting;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Contracts.Enums;
using MIN.Cli.Infrastructure.Services;
using MIN.Core.Stores.Contracts.Interfaces;

namespace MIN.Cli.Commands.System;

/// <summary>
/// Команда настройки фильтра событий в консоли
/// </summary>
public class ListenCommand : ICliCommand
{
    private readonly static string categoryNames = string.Join(", ", Enum.GetNames<PrinterCategory>().Select(n => n.ToLowerInvariant()));
    private readonly ConsoleEventPrinter printer;
    private readonly IConsole console;
    private readonly IRoomStore roomStore;
    private readonly IRoomFactory roomFactory;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ListenCommand"/>
    /// </summary>
    public ListenCommand(ConsoleEventPrinter printer,
        IConsole console,
        IRoomStore roomStore,
        IRoomFactory roomFactory)
    {
        this.printer = printer;
        this.console = console;
        this.roomStore = roomStore;
        this.roomFactory = roomFactory;
    }

    string ICliCommand.Name => "listen";

    string ICliCommand.Description => "Фильтр вывода событий (ошибки выводятся всегда)";

    string ICliCommand.Usage => "[all|<категория>...] -room <номер|id|имя|all>";

    Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        var categories = new List<PrinterCategory>();
        Guid? roomFilter = null;
        var resetAll = false;
        var setRoom = false;

        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] is "-room" or "--room")
            {
                if (i + 1 >= args.Length)
                {
                    throw new CliArgsException("Ожидается комната: -room <номер|id|имя|all>");
                }

                var target = args[++i];
                roomFilter = target.Equals("all", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : RoomsCommand.ResolveRoom(roomStore, roomFactory, target).Id;
                setRoom = true;
            }
            else if (args[i].Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                resetAll = true;
            }
            else
            {
                categories.Add(ParseCategory(args[i]));
            }
        }

        if (resetAll)
        {
            printer.SetCategories(Enum.GetValues<PrinterCategory>());
        }
        else if (categories.Count > 0)
        {
            printer.SetCategories(categories);
        }

        if (setRoom)
        {
            printer.SetRoomFilter(roomFilter);
        }

        var rooms = printer.GetRoomFilter() is { } filter
            ? $"комната: {GetRoomName(filter)}"
            : "комнаты: все";

        console.WriteLine($"Фильтр: {string.Join(", ", printer.GetCategories().Select(c => c.ToString().ToLowerInvariant()))}; {rooms}");
        return Task.CompletedTask;
    }

    /// <summary>
    /// Имя комнаты для вывода фильтра
    /// </summary>
    private string GetRoomName(Guid roomId) =>
        roomStore.TryGetRoom(roomId, out var room) ? room.Name : roomId.ToString()[..8];

    /// <summary>
    /// Разобрать категорию по имени
    /// </summary>
    private static PrinterCategory ParseCategory(string value)
        => Enum.TryParse<PrinterCategory>(value, ignoreCase: true, out var parsed)
            ? parsed
            : throw new CliArgsException($"Неизвестная категория: {value}. Доступно: {categoryNames}");
}
