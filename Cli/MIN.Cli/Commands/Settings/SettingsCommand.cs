using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Core.Stores.Contracts.Interfaces;

namespace MIN.Cli.Commands.Settings;

/// <summary>
/// Команда просмотра настроек текущей комнаты
/// </summary>
public class SettingsCommand : ICliCommand
{
    private readonly IRoomStore roomStore;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="SettingsCommand"/>
    /// </summary>
    public SettingsCommand(IRoomStore roomStore, IRoomSelection selection, IConsole console)
    {
        this.roomStore = roomStore;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "settings";

    string ICliCommand.Description => "Показать настройки текущей комнаты";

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

        console.WriteLine($"Комната \"{room.Name}\" ({room.Id}) — {(room.IsOnline ? "онлайн" : "офлайн")}");
        console.WriteLine($"Хост: {room.HostParticipant.Name}");
        console.WriteLine($"Лимит участников: {FormatLimit(room.MaximumParticipants)}");
        console.WriteLine($"Пароль: {(room.HasPassword ? "установлен" : "нет")}");
        console.WriteLine($"Правила: {room.Rules ?? "нет"}");

        var limits = room.Limits;

        if (limits is null)
        {
            return Task.CompletedTask;
        }

        console.WriteLine("Лимиты (команда set):");
        console.WriteLine($"  joins (входов в минуту): {FormatLimit(limits.MaxJoinsPerMinute)}");
        console.WriteLine($"  slowmode (задержка сообщений, сек): {FormatLimit(limits.SlowModeSeconds)}");
        console.WriteLine($"  msglen (длина сообщения): {FormatLimit(limits.MaxMessageLength)}");
        console.WriteLine($"  history (сообщений в истории): {FormatLimit(limits.MaxHistoryMessages)}");
        console.WriteLine($"  filesize (максимальный размер файла): {FormatLimit(limits.MaxFileSizeBytes)} ({CliFormat.FormatSize(limits.MaxFileSizeBytes)})");
        console.WriteLine($"  storage (всего хранилища): {FormatLimit(limits.MaxTotalStorageBytes)} ({CliFormat.FormatSize(limits.MaxTotalStorageBytes)})");
        console.WriteLine($"  files (кол-во файлов): {FormatLimit(limits.MaxFileCount)}");
        console.WriteLine($"  transfers (активных передач): {FormatLimit(limits.MaxActiveTransfers)}");
        console.WriteLine($"  sessions (активных сессий): {FormatLimit(limits.MaxActiveSessions)}");
        console.WriteLine($"  calls (голосовые звонки): {FormatBool(limits.CallsAllowed)}");
        console.WriteLine($"  screendemo (демонстрация экрана): {FormatBool(limits.ScreenDemoAllowed)}");

        return Task.CompletedTask;
    }

    /// <summary>
    /// Ноль означает отсутствие лимита
    /// </summary>
    private static string FormatLimit(long value) => value == 0 ? "0 (нет)" : value.ToString();

    private static string FormatBool(bool value) => value ? "вкл" : "выкл";
}
