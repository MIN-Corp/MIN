using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Services.Contracts.Interfaces.Helpers;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Discovery.Services.Contracts.Interfaces;

namespace MIN.Cli.Commands.Settings;

/// <summary>
/// Команда просмотра и изменения сетевых настроек текущей комнаты
/// </summary>
public class NetworkCommand : ICliCommand
{
    private readonly IRoomService roomService;
    private readonly IDiscoveryService discoveryService;
    private readonly IRoomStore roomStore;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="NetworkCommand"/>
    /// </summary>
    public NetworkCommand(IRoomService roomService,
        IDiscoveryService discoveryService,
        IRoomStore roomStore,
        IRoomSelection selection,
        IConsole console)
    {
        this.roomService = roomService;
        this.discoveryService = discoveryService;
        this.roomStore = roomStore;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "network";

    string ICliCommand.Description => "Сетевые настройки комнаты";

    string ICliCommand.Usage => "[port <N> | discovery <on|off>]";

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

        if (args.Length == 0)
        {
            Show(room);
            return;
        }

        var options = room.LocalRoomSettings.NetworkOptions;

        switch (args[0].ToLowerInvariant())
        {
            case "port":
                options.PrefferredPort = ParsePort(args);
                break;

            case "discovery":
                options.EnableLocalDiscovery = ParseOnOff(args);
                break;

            default:
                throw new CliArgsException($"Неизвестный ключ: {args[0]}. Доступно: port, discovery");
        }

        var roomInfo = new RoomInfo(room);
        await roomService.UpdateNetworkOutOfSettings(roomInfo, options, ct);
        await discoveryService.ManageDiscoveryOutOfSettings(roomInfo,
            room.ConnectionAddresses,
            options,
            room.LocalRoomSettings.NetworkOptions,
            ct);

        console.WriteLine("Сетевые настройки обновлены:");
        room.LocalRoomSettings.NetworkOptions = options;
        Show(room);

        if (args[0].Equals("port", StringComparison.OrdinalIgnoreCase))
        {
            console.WriteLine("Примечание: новый порт применяется при следующем запуске комнаты (`host`)");
        }
    }

    /// <summary>
    /// Показать текущие сетевые настройки и адреса
    /// </summary>
    private void Show(Room room)
    {
        var options = room.LocalRoomSettings.NetworkOptions;
        console.WriteLine($"Предпочитаемый порт: {options.PrefferredPort}");
        console.WriteLine($"Локальное обнаружение: {(options.EnableLocalDiscovery ? "вкл" : "выкл")}");
        console.WriteLine($"Port forwarding: {(options.EnablePortForwarding ? "вкл" : "выкл")}");
        console.WriteLine($"Radmin: {(options.EnableRadmin ? "вкл" : "выкл")}");
        console.WriteLine($"Web: {(options.EnableWeb ? "вкл" : "выкл")}");
        console.WriteLine($"Адреса: {string.Join(", ", room.ConnectionAddresses.Select(e => e.GetAddress()))}");
    }

    private static ushort ParsePort(string[] args)
    {
        if (args.Length != 2 || !ushort.TryParse(args[1], out var port) || port < 1)
        {
            throw new CliArgsException("Ожидается порт 1..65535: network port <N>");
        }

        return port;
    }

    private static bool ParseOnOff(string[] args)
        => args.Length == 2 && args[1].ToLowerInvariant() switch
        {
            "on" or "вкл" or "true" => true,
            "off" or "выкл" or "false" => false,
            _ => throw new CliArgsException("Ожидается on/off: network discovery <on|off>"),
        };
}
