using MIN.Cli.Contracts.Interfaces;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Interfaces.Helpers;

namespace MIN.Cli.Commands.Moderation;

/// <summary>
/// Команда списка забаненных участников текущей комнаты
/// </summary>
public class BlackListCommand : ICliCommand
{
    private readonly IRoomService roomService;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="BlackListCommand"/>
    /// </summary>
    public BlackListCommand(IRoomService roomService, IRoomSelection selection, IConsole console)
    {
        this.roomService = roomService;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "blacklist";

    string ICliCommand.Description => "Показать забаненных участников";

    string? ICliCommand.Usage => null;

    async Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        if (selection.CurrentRoomId is not { } roomId)
        {
            console.WriteLine("Комната не выбрана. Используйте `create`, `use <номер>` или `host`.");
            return;
        }

        var bans = await roomService.GetBannedParticipantsAsync(roomId, ct);

        if (bans.Count == 0)
        {
            console.WriteLine("Чёрный список пуст.");
            return;
        }

        foreach (var ban in bans)
        {
            var ip = ban.IsIpBanned ? $" (IP: {ban.IpAddress ?? "неизвестен"})" : string.Empty;
            console.WriteLine($"- {ban.Name} — до {ban.FormatUnbanDate()}, причина: {ban.Reason}{ip} ({ban.ParticipantId})");
        }
    }
}
