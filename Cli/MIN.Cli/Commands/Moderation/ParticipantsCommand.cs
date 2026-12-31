using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Core.Entities;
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
            console.WriteLine("Комната не выбрана. Используйте `create`, `use <номер>` или `host`.");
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
            var admin = room.LocalRoomSettings.ParticipantRoles.TryGetValue(participant.Id, out var role)
                        && role == ParticipantRole.Admin ? "  [админ]" : string.Empty;
            var status = participant.CurrentStatus == OnlineStatus.Online
                ? "онлайн"
                : $"офлайн (был: {participant.LastSeenOnline:dd.MM HH:mm})";

            console.WriteLine($"- {participant.Name} — {status}{host}{admin} ({participant.Id})");
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Порядок списка: хост, затем по имени; его же используют kick/ban
    /// </summary>
    static internal IEnumerable<Participant> OrderParticipants(IEnumerable<Participant> participants, Guid hostId) =>
        participants
            .OrderBy(p => p.Id == hostId ? 0 : 1)
            .ThenBy(p => p.Name, StringComparer.Ordinal);

    /// <summary>
    /// Разрешить цель по номеру из `participants`, Id или точному имени
    /// </summary>
    static internal Participant ResolveParticipant(Room room, Guid hostId, string target)
    {
        var participants = OrderParticipants(room.CurrentParticipants, hostId).ToList();

        if (Guid.TryParse(target, out var participantId))
        {
            return participants.FirstOrDefault(p => p.Id == participantId)
                   ?? throw new CliArgsException($"Участник не найден: {target}");
        }

        if (int.TryParse(target, out var index) && index >= 1 && index <= participants.Count)
        {
            return participants[index - 1];
        }

        var matches = participants
            .Where(p => p.Name.Equals(target, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (matches.Count != 1)
        {
            throw new CliArgsException(matches.Count == 0
                ? $"Участник не найден: {target}"
                : $"Неоднозначное имя участника: {target}");
        }

        return matches[0];
    }
}
