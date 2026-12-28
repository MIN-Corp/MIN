using System.Net;
using MIN.Cli.Contracts.Attributes;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Core.Entities;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Exceptions;
using MIN.Core.Services.Contracts.Interfaces.Lifecycle;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Registries.Interfaces;
using MIN.Core.Transport.Contracts.Interfaces;
using MIN.Core.Transport.TcpSockets.Models;

namespace MIN.Cli.Commands.Hosting;

/// <summary>
/// Команда подключения к комнате как клиент
/// </summary>
public class ConnectCommand : ICliCommand
{
    private readonly static string usage = CliArgsBinder.BuildUsage(typeof(ConnectArgs));
    private const int MaxPasswordAttempts = 3;
    private readonly RoomJoinService joinService;
    private readonly IRoomStore roomStore;
    private readonly IRoomFactory roomFactory;
    private readonly IRoomSelection selection;
    private readonly IConsole console;
    private readonly ITermsGate termsGate;
    private readonly IIdentityService identityService;
    private readonly IRoomLifecycleManager lifecycle;
    private readonly IRoomConnectionRegistry registry;
    private readonly IRoomRulesAcceptanceStore rulesStore;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ConnectCommand"/>
    /// </summary>
    public ConnectCommand(RoomJoinService joinService,
        IRoomStore roomStore,
        IRoomFactory roomFactory,
        IRoomSelection selection,
        IConsole console,
        ITermsGate termsGate,
        IIdentityService identityService,
        IRoomLifecycleManager lifecycle,
        IRoomConnectionRegistry registry,
        IRoomRulesAcceptanceStore rulesStore)
    {
        this.joinService = joinService;
        this.roomStore = roomStore;
        this.roomFactory = roomFactory;
        this.selection = selection;
        this.console = console;
        this.termsGate = termsGate;
        this.identityService = identityService;
        this.lifecycle = lifecycle;
        this.registry = registry;
        this.rulesStore = rulesStore;
    }

    string ICliCommand.Name => "connect";

    string ICliCommand.Description => "Подключиться к комнате как клиент";

    string ICliCommand.Usage => usage;

    async Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        var a = CliArgsBinder.Bind<ConnectArgs>(args);

        if (!await termsGate.EnsureAcceptedAsync(a.AcceptTerms, ct))
        {
            return;
        }

        if (TryParseEndpoint(a.Target, out var endpoint))
        {
            await JoinAsync(endpoint, expectedRoomId: null, a.Password, ct);
            return;
        }

        var room = RoomsCommand.ResolveRoom(roomStore, roomFactory, a.Target);

        if (!room.ConnectionAddresses.Any())
        {
            console.WriteLine($"У комнаты \"{room.Name}\" нет сохранённых адресов — укажите ip:port");
            return;
        }

        foreach (var address in room.ConnectionAddresses.ToList())
        {
            if (await JoinAsync(address, room.Id, a.Password, ct) is not { } joined)
            {
                continue;
            }

            selection.SetRoom(joined.Id);
            return;
        }
    }

    /// <summary>
    /// Политика подключения: пароль по запросу, подтверждение смены комнаты
    /// </summary>
    private async Task<Room?> JoinAsync(IEndpoint endpoint, Guid? expectedRoomId, string? password, CancellationToken ct)
    {
        console.WriteLine($"Подключение к {endpoint.GetAddress()}...");

        for (var attempt = 1; ; attempt++)
        {
            var outcome = await joinService.JoinAsync(endpoint, expectedRoomId, password, ct);

            if (outcome.Room is not null)
            {
                if (!ConfirmRules(outcome.Room))
                {
                    await LeaveRoomAsync(outcome.Room);
                    return null;
                }

                console.WriteLine($"[ok] Подключено к комнате \"{outcome.Room.Name}\"");
                selection.SetRoom(outcome.Room.Id);
                return outcome.Room;
            }

            if (outcome.Mismatch is { } mismatch)
            {
                if (!ConfirmJoinNew(mismatch))
                {
                    return null;
                }

                var joinPassword = mismatch.ActualRoom.HasPassword ? PromptPassword() : null;
                var retry = await joinService.JoinAsync(endpoint, mismatch.ActualRoom.Id, joinPassword, ct);

                if (retry.Room is not null)
                {
                    console.WriteLine($"[ok] Подключено к комнате \"{retry.Room.Name}\"");
                    selection.SetRoom(retry.Room.Id);
                    return retry.Room;
                }

                console.WriteLine($"Ошибка подключения: {retry.ErrorMessage ?? retry.Mismatch?.Message}");
                return null;
            }

            if (outcome.PasswordRejected)
            {
                if (attempt >= MaxPasswordAttempts)
                {
                    console.WriteLine("Превышено число попыток ввода пароля");
                    return null;
                }

                password = PromptPassword();
                continue;
            }

            console.WriteLine($"Ошибка подключения: {outcome.ErrorMessage}");
            return null;
        }
    }

    /// <summary>
    /// Разобрать адрес ip:port (только IP-адреса; номер комнаты — не адрес)
    /// </summary>
    private static bool TryParseEndpoint(string target, out TcpEndpoint endpoint)
    {
        if (!target.Contains(':'))
        {
            endpoint = null!;
            return false;
        }

        if (IPEndPoint.TryParse(target, out var parsed))
        {
            endpoint = new TcpEndpoint { IpAddress = parsed.Address.ToString(), Port = parsed.Port };
            return true;
        }

        endpoint = null!;
        return false;
    }

    private string PromptPassword()
    {
        console.Write("Введите пароль комнаты: ");
        return console.ReadLine() ?? string.Empty;
    }

    private bool ConfirmJoinNew(RoomIdentityMismatchException mismatch)
    {
        console.WriteLine($"По адресу комната \"{mismatch.ActualRoom.Name}\" ({mismatch.ActualRoom.Id}) отличается от ожидаемой");
        console.Write("Подключиться к ней как к новой комнате? (y/n): ");
        var answer = console.ReadLine()?.Trim().ToLowerInvariant();
        return answer is "y" or "yes" or "д" or "да";
    }

    /// <summary>
    /// Показать правила комнаты и получить согласие (хосту и комнатам без правил — сразу true)
    /// </summary>
    private bool ConfirmRules(Room room)
    {
        if (room.HostParticipant.Id == identityService.SelfParticipant.Id
            || string.IsNullOrWhiteSpace(room.Rules))
        {
            return true;
        }

        var rulesHash = IRoomRulesAcceptanceStore.ComputeHash(room.Rules);

        if (rulesStore.IsAccepted(room.Id, rulesHash))
        {
            return true;
        }

        console.WriteLine($"Правила комнаты \"{room.Name}\":");
        console.WriteLine(room.Rules);
        console.Write("Принимаете правила? (да/нет): ");

        var answer = console.ReadLine()?.Trim().ToLowerInvariant();

        if (answer is not ("y" or "yes" or "д" or "да"))
        {
            return false;
        }

        rulesStore.Accept(room.Id, rulesHash);
        return true;
    }

    /// <summary>
    /// Отключиться от комнаты, если правила отклонены
    /// </summary>
    private async Task LeaveRoomAsync(Room room)
    {
        var connectionId = registry.TryGetClientConnectionIdByRoomId(room.Id, out var live)
            ? live
            : Guid.Empty;

        await lifecycle.DisconnectAsync(room.Id, connectionId);
        console.WriteLine($"Отключено от комнаты \"{room.Name}\": правила не приняты");
    }

    private sealed class ConnectArgs
    {
        /// <summary>
        /// Адрес комнаты или номер из `rooms`
        /// </summary>
        [CliPositional(0, Required = true, Meta = "ip:port|номер", Description = "Адрес комнаты (ip:port) или номер комнаты из `rooms` для переподключения")]
        public string Target { get; init; } = null!;

        /// <summary>
        /// Пароль комнаты
        /// </summary>
        [CliOption("password", Meta = "пароль", Description = "Пароль комнаты")]
        public string? Password { get; init; }

        /// <summary>
        /// Принять условия использования без вопроса (для автоматизации)
        /// </summary>
        [CliOption("accept-terms", Description = "Принять условия использования без подтверждения")]
        public bool AcceptTerms { get; init; }
    }
}
