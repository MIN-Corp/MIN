using MIN.Cli.Contracts.Interfaces;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Stores.Contracts.Interfaces;

namespace MIN.Cli.Commands.Moderation;

/// <summary>
/// Команда списка участников текущей комнаты
/// </summary>
public class ParticipantsCommand : ICliCommand
{
    private readonly IRoomStore roomStore;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ParticipantsCommand"/>
    /// </summary>
    public ParticipantsCommand(IRoomStore roomStore, IRoomSelection selection, IConsole console)
    {
        this.roomStore = roomStore;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "participants";

    string ICliCommand.Description => "Показать участников текущей комнаты";

    string? ICliCommand.Usage => null;

    Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        if (selection.CurrentRoomId is not { } roomId)
        {
            console.WriteLine("Комната не выбрана. Используйте `use <номер>` или `host`.");
            return Task.CompletedTask;
        }

        if (!roomStore.TryGetRoom(roomId, out var room))
        {
            console.WriteLine("Комната не найдена.");
            return Task.CompletedTask;
        }

        var hostId = roomStore.GetRoomHostParticipantId(roomId);

        foreach (var participant in room.CurrentParticipants
                     .OrderBy(p => p.Id == hostId ? 0 : 1)
                     .ThenBy(p => p.Name, StringComparer.Ordinal))
        {
            var host = participant.Id == hostId ? "  [хост]" : string.Empty;
            var status = participant.CurrentStatus == OnlineStatus.Online
                ? "онлайн"
                : $"офлайн (был: {participant.LastSeenOnline:dd.MM HH:mm})";

            console.WriteLine($"- {participant.Name} — {status}{host} ({participant.Id})");
        }

        return Task.CompletedTask;
    }
}
