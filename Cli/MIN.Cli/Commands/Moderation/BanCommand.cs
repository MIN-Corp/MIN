using MIN.Cli.Contracts.Attributes;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Contracts.Exceptions;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Extensions;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Interfaces.Helpers;
using MIN.Core.Stores.Contracts.Interfaces;

namespace MIN.Cli.Commands.Moderation;

/// <summary>
/// Команда бана участника в текущей комнате
/// </summary>
public class BanCommand : ICliCommand
{
    private readonly static string usage = CliArgsBinder.BuildUsage(typeof(BanArgs));
    private readonly IRoomService roomService;
    private readonly IRoomStore roomStore;
    private readonly IIdentityService identityService;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="BanCommand"/>
    /// </summary>
    public BanCommand(IRoomService roomService,
        IRoomStore roomStore,
        IIdentityService identityService,
        IRoomSelection selection,
        IConsole console)
    {
        this.roomService = roomService;
        this.roomStore = roomStore;
        this.identityService = identityService;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "ban";

    string ICliCommand.Description => "Забанить участника";

    string ICliCommand.Usage => usage;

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

        var a = CliArgsBinder.Bind<BanArgs>(args);
        var duration = ParseDuration(a.Duration);
        var hostId = roomStore.GetRoomHostParticipantId(roomId);
        var participant = ParticipantsCommand.ResolveParticipant(room, hostId, a.Target);

        if (participant.Id == identityService.SelfParticipant.Id)
        {
            throw new CliArgsException("Нельзя применить это действие к себе");
        }

        await roomService.BanParticipantAsync(roomId, participant.Id, participant.Name, a.Reason ?? string.Empty, duration, a.BanIp, ct);

        var until = duration.ToUnbanDate();
        console.WriteLine($"Участник \"{participant.Name}\" забанен{(until.HasValue ? $" до {until:dd.MM.yyyy HH:mm}" : " навсегда")}{(a.BanIp ? " (вместе с IP)" : string.Empty)}");
    }

    /// <summary>
    /// Разобрать длительность бана: имена enum или короткие формы (1d, 1w, 2w, 1mo, 3mo, 1y, perm)
    /// </summary>
    private static BanDuration ParseDuration(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return BanDuration.Permanent;
        }

        return value.ToLowerInvariant() switch
        {
            "day" or "d" or "1d" => BanDuration.Day,
            "week" or "w" or "1w" => BanDuration.Week,
            "twoweeks" or "2w" => BanDuration.TwoWeeks,
            "month" or "mo" or "1mo" => BanDuration.Month,
            "threemonths" or "3mo" => BanDuration.ThreeMonths,
            "year" or "y" or "1y" => BanDuration.Year,
            "permanent" or "perm" or "forever" => BanDuration.Permanent,
            _ => throw new CliArgsException($"Неизвестная длительность бана: {value} (day/week/2weeks/month/3months/year/permanent)"),
        };
    }

    private sealed class BanArgs
    {
        /// <summary>
        /// Цель: номер из `participants`, Id или имя
        /// </summary>
        [CliPositional(0, Required = true, Meta = "номер|id|имя", Description = "Участник для бана")]
        public string Target { get; init; } = null!;

        /// <summary>
        /// Причина бана
        /// </summary>
        [CliOption("reason", Meta = "текст", Description = "Причина бана")]
        public string? Reason { get; init; }

        /// <summary>
        /// Длительность бана
        /// </summary>
        [CliOption("duration", Meta = "срок", Description = "Длительность: day/week/2weeks/month/3months/year/permanent (по умолчанию permanent)")]
        public string? Duration { get; init; }

        /// <summary>
        /// Бан по IP
        /// </summary>
        [CliOption("ip", Description = "Забанить также по IP-адресу")]
        public bool BanIp { get; init; }
    }
}
