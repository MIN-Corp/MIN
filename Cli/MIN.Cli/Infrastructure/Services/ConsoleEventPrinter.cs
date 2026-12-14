using MIN.Cli.Contracts.Interfaces;
using MIN.Chat.Events;
using MIN.Cli.Contracts.Enums;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Events;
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

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ConsoleEventPrinter"/>
    /// </summary>
    public ConsoleEventPrinter(IEventBus bus, IConsole console)
    {
        this.console = console;

        subscriptions.Add(bus.Subscribe<ChatTextMessageReceivedEvent>((e, _) =>
            Show(PrinterCategory.Chat, $"[{e.Message.Timestamp:HH:mm}] {e.Message.SenderName}: {e.Message.Content}")));
        subscriptions.Add(bus.Subscribe<ParticipantJoinedEvent>((e, _) =>
            Show(PrinterCategory.Participants, $"--> {e.Message.Participant.Name} присоединился")));
        subscriptions.Add(bus.Subscribe<ParticipantLeftEvent>((e, _) =>
            Show(PrinterCategory.Participants, $"<-- {e.Message.Participant.Name} покинул комнату")));
        subscriptions.Add(bus.Subscribe<FileMetaDataMessageReceivedEvent>((e, _) =>
            Show(PrinterCategory.Files, $"++ файл {e.Message.FileName} ({FormatSize(e.Message.FileSize)}) от {e.Message.SenderName}")));
        subscriptions.Add(bus.Subscribe<FileTransferStartedEvent>((e, _) =>
            Show(PrinterCategory.Files, $"== передача началась: {e.FileName} ({FormatSize(e.FileSize)})")));
        subscriptions.Add(bus.Subscribe<FileTransferCompletedEvent>((e, _) =>
            Show(PrinterCategory.Files, e.FilePath is null
                ? "== передача завершена"
                : $"== передача завершена: {e.FilePath}")));
        subscriptions.Add(bus.Subscribe<FileTransferFailedEvent>((e, _) =>
            Show(PrinterCategory.Files, $"! передача не удалась: {e.ErrorMessage ?? "без причины"}")));
        subscriptions.Add(bus.Subscribe<ErrorOccurredEvent>((e, _) =>
            Show(PrinterCategory.Errors, $"[ошибка] {e.ErrorMessage}")));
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

    /// <inheritdoc cref="IDisposable.Dispose" />
    public void Dispose()
    {
        foreach (var subscription in subscriptions)
        {
            subscription.Dispose();
        }

        subscriptions.Clear();
    }

    private Task Show(PrinterCategory category, string message)
    {
        lock (filterLock)
        {
            if (category != PrinterCategory.Errors && !categories.Contains(category))
            {
                return Task.CompletedTask;
            }
        }

        console.WriteLine(message);
        return Task.CompletedTask;
    }

    private static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} Б",
        < 1024 * 1024 => $"{(double)bytes / 1024:F1} КБ",
        < 1024L * 1024 * 1024 => $"{(double)bytes / (1024 * 1024):F1} МБ",
        _ => $"{(double)bytes / (1024L * 1024 * 1024):F1} ГБ",
    };
}
