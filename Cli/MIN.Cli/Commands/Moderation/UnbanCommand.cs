using MIN.Cli.Contracts.Attributes;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Contracts.Exceptions;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Core.Entities.Contracts.Models;

namespace MIN.Cli.Commands.Moderation;

/// <summary>
/// Команда разбана участника в текущей комнате
/// </summary>
public class UnbanCommand : ICliCommand
{
    private readonly static string usage = CliArgsBinder.BuildUsage(typeof(UnbanArgs));
    private readonly IChatRoomService chatRoomService;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="UnbanCommand"/>
    /// </summary>
    public UnbanCommand(IChatRoomService chatRoomService, IRoomSelection selection, IConsole console)
    {
        this.chatRoomService = chatRoomService;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "unban";

    string ICliCommand.Description => "Разбанить участника";

    string ICliCommand.Usage => usage;

    async Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        if (selection.CurrentRoomId is not { } roomId)
        {
            console.WriteLine("Комната не выбрана. Используйте `create`, `use <номер>` или `host`.");
            return;
        }

        var a = CliArgsBinder.Bind<UnbanArgs>(args);
        var bans = await chatRoomService.GetBannedParticipantsAsync(roomId, ct);
        var target = bans.FirstOrDefault(b => b.ParticipantId.ToString().Equals(a.Target, StringComparison.OrdinalIgnoreCase))
            ?? (Guid.TryParse(a.Target, out _)
                ? null
                : UniqueByName(bans, a.Target));

        if (target is null)
        {
            throw new CliArgsException($"Бан не найден: {a.Target}. Смотрите `blacklist`.");
        }

        await chatRoomService.UnbanParticipantAsync(roomId, target.ParticipantId, ct);
        console.WriteLine($"Участник \"{target.Name}\" разбанен");
    }

    /// <summary>
    /// Найти бан по точному имени; неоднозначность — ошибка
    /// </summary>
    private static BanInfo? UniqueByName(IReadOnlyList<BanInfo> bans, string name)
    {
        var matches = bans.Where(b => b.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();

        if (matches.Count > 1)
        {
            throw new CliArgsException($"Неоднозначное имя: {name}. Укажите Id из `blacklist`.");
        }

        return matches.SingleOrDefault();
    }

    private sealed class UnbanArgs
    {
        /// <summary>
        /// Цель: Id из `bans` или имя
        /// </summary>
        [CliPositional(0, Required = true, Meta = "id|имя", Description = "Забаненный участник (см. `blacklist`)")]
        public string Target { get; init; } = null!;
    }
}
