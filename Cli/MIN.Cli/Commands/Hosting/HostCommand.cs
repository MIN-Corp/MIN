using MIN.Cli.Contracts.Attributes;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Interfaces.Lifecycle;
using MIN.Core.Stores.Contracts.Interfaces;

namespace MIN.Cli.Commands.Hosting;

/// <summary>
/// Команда повторного запуска сохранённой комнаты
/// </summary>
public class HostCommand : ICliCommand
{
    private readonly static string usage = CliArgsBinder.BuildUsage(typeof(HostArgs));
    private readonly IRoomLifecycleManager lifecycle;
    private readonly IRoomStore roomStore;
    private readonly IRoomFactory roomFactory;
    private readonly IIdentityService identityService;
    private readonly IRoomSelection selection;
    private readonly IConsole console;
    private readonly ITermsGate termsGate;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="HostCommand"/>
    /// </summary>
    public HostCommand(IRoomLifecycleManager lifecycle,
        IRoomStore roomStore,
        IRoomFactory roomFactory,
        IIdentityService identityService,
        IRoomSelection selection,
        IConsole console,
        ITermsGate termsGate)
    {
        this.lifecycle = lifecycle;
        this.roomStore = roomStore;
        this.roomFactory = roomFactory;
        this.identityService = identityService;
        this.selection = selection;
        this.console = console;
        this.termsGate = termsGate;
    }

    string ICliCommand.Name => "host";

    string ICliCommand.Description => "Запустить сохранённую комнату";

    string ICliCommand.Usage => usage;

    async Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        var a = CliArgsBinder.Bind<HostArgs>(args);

        if (!await termsGate.EnsureAcceptedAsync(a.AcceptTerms, ct))
        {
            return;
        }

        if (!TryResolveTarget(a.Target, out var room))
        {
            return;
        }

        if (roomStore.GetRoomHostParticipantId(room.Id) != identityService.SelfParticipant.Id)
        {
            throw new CliArgsException("Вы не являетесь хостом этой комнаты");
        }

        if (room.IsOnline)
        {
            selection.SetRoom(room.Id);
            console.WriteLine($"Комната \"{room.Name}\" уже онлайн — выбрана");
            return;
        }

        if (a.Port is < 0 or > ushort.MaxValue)
        {
            throw new CliArgsException($"Порт должен быть в диапазоне 0..{ushort.MaxValue}");
        }

        // RoomInfo(IRoomData) сохраняет Id — по нему движок понимает, что это rehost,
        // и восстанавливает LocalRoomSettings (баны, пароль, кастомные адреса)
        var roomInfo = new RoomInfo(room);
        var networkOptions = room.LocalRoomSettings.NetworkOptions;

        if (a.Port.HasValue)
        {
            networkOptions.PrefferredPort = (ushort)a.Port.Value;
        }

        var hosted = await lifecycle.StartHostingAsync(roomInfo, networkOptions, a.Password, ct);
        selection.SetRoom(hosted.Id);
        console.WriteLine($"Комната \"{hosted.Name}\" запущена повторно: {string.Join(", ", hosted.ConnectionAddresses.Select(e => e.GetAddress()))}");
    }

    /// <summary>
    /// Разрешить цель: без аргумента — текущая комната; иначе номер/Id/имя как в `use`
    /// </summary>
    private bool TryResolveTarget(string? target, out Room room)
    {
        if (target is null)
        {
            if (selection.CurrentRoomId is { } roomId
                && roomStore.TryGetRoom(roomId, out room!))
            {
                return true;
            }

            console.WriteLine("Комната не выбрана. Используйте `create`, `use <номер>` или `host`.");
            room = null!;
            return false;

        }

        var rooms = RoomsCommand.OrderRooms(roomStore.GetAllRooms(), roomFactory).ToList();
        Room? resolved;

        if (Guid.TryParse(target, out var existingRoomId))
        {
            resolved = rooms.FirstOrDefault(r => r.Id == existingRoomId);
        }
        else if (int.TryParse(target, out var index) && index >= 1 && index <= rooms.Count)
        {
            resolved = rooms[index - 1];
        }
        else
        {
            var matches = rooms
                .Where(r => r.Name.Equals(target, StringComparison.OrdinalIgnoreCase))
                .ToList();
            resolved = matches.Count == 1 ? matches[0] : null;
        }

        room = resolved ?? throw new CliArgsException($"Комната не найдена: {target}");
        return true;
    }

    private sealed class HostArgs
    {
        /// <summary>
        /// Комната для запуска; без аргумента — текущая
        /// </summary>
        [CliPositional(0, Meta = "номер|id|имя", Description = "Комната для запуска; без аргумента — текущая")]
        public string? Target { get; init; }

        /// <summary>
        /// Предпочитаемый порт
        /// </summary>
        [CliOption("port", Meta = "N", Description = "Предпочитаемый TCP порт (по умолчанию — сохранённый)")]
        public int? Port { get; init; }

        /// <summary>
        /// Новый пароль
        /// </summary>
        [CliOption("password", Meta = "пароль", Description = "Заменить пароль комнаты (иначе остаётся прежний)")]
        public string? Password { get; init; }

        /// <summary>
        /// Принять условия использования без вопроса (для автоматизации)
        /// </summary>
        [CliOption("accept-terms", Description = "Принять условия использования без подтверждения")]
        public bool AcceptTerms { get; init; }
    }
}
