using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Services.Contracts.Interfaces.Helpers;
using MIN.Core.Services.Contracts.Interfaces.Lifecycle;
using MIN.Core.Stores.Contracts.Interfaces;

namespace MIN.Cli.Commands.Settings;

/// <summary>
/// Команда изменения настроек текущей комнаты
/// </summary>
public class SetCommand : ICliCommand
{
    private readonly IRoomService roomService;
    private readonly IRoomLifecycleManager lifecycle;
    private readonly IRoomStore roomStore;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="SetCommand"/>
    /// </summary>
    public SetCommand(IRoomService roomService, IRoomLifecycleManager lifecycle, IRoomStore roomStore, IRoomSelection selection, IConsole console)
    {
        this.roomService = roomService;
        this.lifecycle = lifecycle;
        this.roomStore = roomStore;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "set";

    string ICliCommand.Description => "Изменить настройку комнаты";

    string ICliCommand.Usage => "name <имя> | max <N> | password <пароль|none> | limit <ключ> <значение> | rules <правила|none>";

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

        if (args.Length < 2)
        {
            throw new CliArgsException("Ожидается ключ настройки. Доступно: name, max, password, limit");
        }

        switch (args[0].ToLowerInvariant())
        {
            case "name":
                await SetName(room, args[1..], ct);
                break;

            case "max":
                await SetMax(room, args[1..], ct);
                break;

            case "password":
                await SetPassword(room, args[1..], ct);
                break;

            case "limit":
                await SetLimit(room, args[1..], ct);
                break;

            case "rules":
                await SetRules(room, args[1..], ct);
                break;

            default:
                throw new CliArgsException($"Неизвестный ключ: {args[0]}. Доступно: name, max, password, limit");
        }
    }

    private async Task SetName(Room room, string[] valueArgs, CancellationToken ct)
    {
        var name = string.Join(' ', valueArgs);

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new CliArgsException("Ожидается новое имя: set name <имя>");
        }

        await ApplyRoomInfoUpdate(room, ri => ri.Name = name, ct);
        console.WriteLine($"Имя комнаты обновлено: \"{name}\"");
    }

    private async Task SetMax(Room room, string[] valueArgs, CancellationToken ct)
    {
        if (valueArgs.Length != 1 || !int.TryParse(valueArgs[0], out var max) || max < 0)
        {
            throw new CliArgsException("Ожидается 0 (без лимита) или число участников: set max <N>");
        }

        await ApplyRoomInfoUpdate(room, ri => ri.MaximumParticipants = max, ct);
        console.WriteLine($"Лимит участников обновлён: {FormatMax(max)}");
    }

    /// <summary>
    /// Ноль означает отсутствие лимита
    /// </summary>
    private static string FormatMax(int max) => max == 0 ? "0 (без лимита)" : max.ToString();

    private async Task SetPassword(Room room, string[] valueArgs, CancellationToken ct)
    {
        var raw = string.Join(' ', valueArgs);

        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new CliArgsException("Ожидается пароль или `none`: set password <пароль|none>");
        }

        var password = raw.Equals("none", StringComparison.OrdinalIgnoreCase) ? null : raw;

        await lifecycle.UpdateRoomPasswordAsync(room.Id, password, ct);
        console.WriteLine(password is null ? "Пароль комнаты снят" : "Пароль комнаты обновлён");
    }

    private async Task SetLimit(Room room, string[] valueArgs, CancellationToken ct)
    {
        switch (valueArgs.Length)
        {
            case < 2:
                throw new CliArgsException("Ожидается ключ и значение: set limit <ключ> <значение>");
            case > 2:
                throw new CliArgsException($"Лишние аргументы: {string.Join(' ', valueArgs[2..])}");
        }

        var limitKey = valueArgs[0].ToLowerInvariant();
        var value = valueArgs[1];

        await ApplyRoomInfoUpdate(room, ri =>
        {
            ri.Limits ??= new RoomLimits();
            ApplyLimit(ri.Limits, limitKey, value);
        }, ct);
        console.WriteLine($"Лимит {limitKey} обновлён: {value}");
    }

    private async Task SetRules(Room room, string[] valueArgs, CancellationToken ct)
    {
        var raw = string.Join(' ', valueArgs);

        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new CliArgsException("Ожидается текст правил или `none`: set rules <правила|none>");
        }

        var rules = raw.Equals("none", StringComparison.OrdinalIgnoreCase) ? null : raw;

        if (rules is { Length: > 2000 })
        {
            throw new CliArgsException("Правила комнаты должны быть до 2000 символов");
        }

        await ApplyRoomInfoUpdate(room, ri => ri.Rules = rules, ct);
        console.WriteLine(rules is null ? "Правила комнаты сняты" : "Правила комнаты обновлены");
    }

    /// <summary>
    /// Применить значение лимита по ключу
    /// </summary>
    private static void ApplyLimit(RoomLimits limits, string key, string value)
    {
        switch (key)
        {
            case "joins":
                limits.MaxJoinsPerMinute = ParseNonNegativeInt(key, value);
                break;

            case "slowmode":
                limits.SlowModeSeconds = ParseNonNegativeInt(key, value);
                break;

            case "msglen":
                limits.MaxMessageLength = ParseNonNegativeInt(key, value);
                break;

            case "history":
                limits.MaxHistoryMessages = ParseNonNegativeInt(key, value);
                break;

            case "filesize":
                limits.MaxFileSizeBytes = ParseNonNegativeLong(key, value);
                break;

            case "storage":
                limits.MaxTotalStorageBytes = ParseNonNegativeLong(key, value);
                break;

            case "files":
                limits.MaxFileCount = ParseNonNegativeInt(key, value);
                break;

            case "transfers":
                limits.MaxActiveTransfers = ParseNonNegativeInt(key, value);
                break;

            case "sessions":
                limits.MaxActiveSessions = ParseNonNegativeInt(key, value);
                break;

            case "calls":
                limits.CallsAllowed = ParseBool(key, value);
                break;

            case "screendemo":
                limits.ScreenDemoAllowed = ParseBool(key, value);
                break;

            default:
                throw new CliArgsException($"Неизвестный ключ лимита: {key}. Доступно: joins, slowmode, msglen, history, filesize, storage, files, transfers, sessions, calls, screendemo");
        }
    }

    private static int ParseNonNegativeInt(string key, string value)
        => int.TryParse(value, out var parsed) && parsed >= 0
            ? parsed
            : throw new CliArgsException($"Неверное значение лимита {key}: {value} (ожидается целое число >= 0)");

    private static long ParseNonNegativeLong(string key, string value)
        => long.TryParse(value, out var parsed) && parsed >= 0
            ? parsed
            : throw new CliArgsException($"Неверное значение лимита {key}: {value} (ожидается число >= 0)");

    private static bool ParseBool(string key, string value)
        => value.ToLowerInvariant() switch
        {
            "on" or "true" or "1" or "да" => true,
            "off" or "false" or "0" or "нет" => false,
            _ => throw new CliArgsException($"Неверное значение лимита {key}: {value} (on/off)"),
        };

    /// <summary>
    /// Изменить RoomInfo и разослать обновление: хост обновится сам через
    /// локальное дублирование RoomInfoUpdatedMessage, клиенты — через fan-out
    /// </summary>
    private async Task ApplyRoomInfoUpdate(Room room, Action<RoomInfo> mutate, CancellationToken ct)
    {
        var roomInfo = new RoomInfo(room);
        mutate(roomInfo);
        await roomService.SendUpdatedRoomInfoAsync(roomInfo, room.ConnectionAddresses, ct);
    }
}
