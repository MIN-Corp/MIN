using System.Collections.Concurrent;
using MIN.Cli.Contracts.Interfaces;
using MIN.Chat.Events;
using MIN.Cli.Contracts.Enums;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Events;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.FileTransfer.Events;

namespace MIN.Cli.Infrastructure.Services;

/// <summary>
/// Вывод событий движка в консоль; ошибки выводятся всегда
/// </summary>
public class ConsoleEventPrinter : IDisposable
{
    private readonly IConsole console;
    private readonly List<IDisposable> subscriptions = [];
    private readonly object filterLock = new();
    private readonly HashSet<PrinterCategory> categories = [.. Enum.GetValues<PrinterCategory>()];
    private readonly IRoomStore roomStore;
    private Guid? roomFilter;

    private const int MaxEventsPerWindow = 20;
    private readonly static TimeSpan floodWindow = TimeSpan.FromSeconds(1);

    private sealed class FloodState
    {
        public DateTime WindowStart = DateTime.UtcNow;
        public int PrintedInWindow;
        public int Suppressed;
    }

    private readonly ConcurrentDictionary<(PrinterCategory Category, Guid? RoomId), FloodState> floodStates = new();

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ConsoleEventPrinter"/>
    /// </summary>
    public ConsoleEventPrinter(IEventBus bus, IRoomStore roomStore, IConsole console)
    {
        this.roomStore = roomStore;
        this.console = console;

        subscriptions.Add(bus.Subscribe<ChatTextMessageReceivedEvent>((e, _) =>
            Show(PrinterCategory.Chat, e.RoomId, $"[{e.Message.Timestamp:HH:mm}] {e.Message.SenderName}: {e.Message.Content}")));
        subscriptions.Add(bus.Subscribe<ParticipantJoinedEvent>((e, _) =>
            Show(PrinterCategory.Participants, e.RoomId, $"--> {e.Message.Participant.Name} присоединился")));
        subscriptions.Add(bus.Subscribe<ParticipantLeftEvent>((e, _) =>
            Show(PrinterCategory.Participants, e.RoomId, $"<-- {e.Message.Participant.Name} покинул комнату")));
        subscriptions.Add(bus.Subscribe<FileMetaDataMessageReceivedEvent>((e, _) =>
            Show(PrinterCategory.Files, e.RoomId, $"++ файл {e.Message.FileName} ({FormatSize(e.Message.FileSize)}) от {e.Message.SenderName}")));
        subscriptions.Add(bus.Subscribe<FileTransferStartedEvent>((e, _) =>
            Show(PrinterCategory.Files, e.RoomId, $"== передача началась: {e.FileName} ({FormatSize(e.FileSize)})")));
        subscriptions.Add(bus.Subscribe<ParticipantRoleChangedEvent>((e, _) =>
            Show(PrinterCategory.Participants, e.RoomId,
                $"*** {GetParticipantName(e.RoomId, e.ParticipantId)} "
                + (e.NewRole == ParticipantRole.Admin ? "теперь администратор" : "больше не администратор"))));

        subscriptions.Add(bus.Subscribe<FileTransferCompletedEvent>((e, _) =>
            Show(PrinterCategory.Files, e.RoomId, e.FilePath is null
                ? "== передача завершена"
                : $"== передача завершена: {e.FilePath}")));
        subscriptions.Add(bus.Subscribe<FileTransferFailedEvent>((e, _) =>
            Show(PrinterCategory.Files, e.RoomId, $"! передача не удалась: {e.ErrorMessage ?? "без причины"}")));
        subscriptions.Add(bus.Subscribe<RoomInfoUpdatedMessageEvent>((e, _) =>
            Show(PrinterCategory.System, e.RoomInfo.Id, e.RoomInfo.Rules is null
                ? "правила комнаты сняты"
                : "правила комнаты обновлены — введите `rules` для просмотра")));
        subscriptions.Add(bus.Subscribe<RoomWentOfflineEvent>((e, _) =>
            Show(PrinterCategory.System, e.RoomId, e.Reason is null
                ? "комната недоступна"
                : $"комната недоступна: {e.Reason}")));
        subscriptions.Add(bus.Subscribe<ErrorOccurredEvent>((e, _) =>
            Show(PrinterCategory.Errors, e.RoomId, $"[ошибка] {e.ErrorMessage}")));
    }


    /// <summary>
    /// Текущие категории вывода
    /// </summary>
    public IReadOnlyCollection<PrinterCategory> GetCategories()
    {
        lock (filterLock)
        {
            return [.. categories];
        }
    }

    /// <summary>
    /// Текущий фильтр комнаты
    /// </summary>
    /// <returns></returns>
    public Guid? GetRoomFilter()
    {
        lock (filterLock)
        {
            return roomFilter;
        }
    }

    /// <summary>
    /// Обновить фильтр категорий (для будущей команды `listen`)
    /// </summary>
    public void SetCategories(IEnumerable<PrinterCategory> newCategories)
    {
        lock (filterLock)
        {
            categories.Clear();
            foreach (var category in newCategories)
            {
                categories.Add(category);
            }
        }
    }

    /// <summary>
    /// Ограничить вывод одной комнатой; null — все комнаты
    /// </summary>
    public void SetRoomFilter(Guid? roomId)
    {
        lock (filterLock)
        {
            roomFilter = roomId;
        }
    }

    private string GetParticipantName(Guid roomId, Guid participantId)
        => roomStore.TryGetRoom(roomId, out var room)
            ? room.CurrentParticipants.FirstOrDefault(p => p.Id == participantId)?.Name ?? participantId.ToString()
            : participantId.ToString();

    /// <inheritdoc cref="IDisposable.Dispose" />
    public void Dispose()
    {
        foreach (var subscription in subscriptions)
        {
            subscription.Dispose();
        }

        subscriptions.Clear();
        floodStates.Clear();
    }

    private Task Show(PrinterCategory category, Guid? roomId, string message)
    {
        lock (filterLock)
        {
            if (category != PrinterCategory.Errors && !categories.Contains(category)
                || roomFilter.HasValue && roomId.HasValue && roomId.Value != roomFilter.Value)
            {
                return Task.CompletedTask;
            }
        }

        if (category == PrinterCategory.Errors)
        {
            console.WriteLine(Prefix(roomId) + message);
            return Task.CompletedTask;
        }

        if (ShouldSuppress(category, roomId))
        {
            return Task.CompletedTask;
        }

        console.WriteLine(Prefix(roomId) + message);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Ограничить флуд: не более MaxEventsPerWindow строк в секунду на категорию и комнату;
    /// излишки подавляются, при следующем окне выводится суммарное уведомление
    /// </summary>
    private bool ShouldSuppress(PrinterCategory category, Guid? roomId)
    {
        var state = floodStates.GetOrAdd((category, roomId), _ => new FloodState());

        lock (state)
        {
            var now = DateTime.UtcNow;

            if (now - state.WindowStart >= floodWindow)
            {
                if (state.Suppressed > 0)
                {
                    console.WriteLine(Prefix(roomId) + $"... (+{state.Suppressed} событий подавлено)");
                }

                state.WindowStart = now;
                state.PrintedInWindow = 0;
                state.Suppressed = 0;
            }

            state.PrintedInWindow++;

            if (state.PrintedInWindow <= MaxEventsPerWindow)
            {
                return false;
            }

            state.Suppressed++;
            return true;

        }
    }

    /// <summary>
    /// Префикс имени комнаты; глобальные события без комнаты — без префикса
    /// </summary>
    private string Prefix(Guid? roomId)
    {
        if (roomId is null)
        {
            return string.Empty;
        }

        return roomStore.TryGetRoom(roomId.Value, out var room)
            ? $"[{room.Name}] "
            : $"[{roomId.Value.ToString()[..8]}] ";
    }

    private static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} Б",
        < 1024 * 1024 => $"{(double)bytes / 1024:F1} КБ",
        < 1024L * 1024 * 1024 => $"{(double)bytes / (1024 * 1024):F1} МБ",
        _ => $"{(double)bytes / (1024L * 1024 * 1024):F1} ГБ",
    };
}
