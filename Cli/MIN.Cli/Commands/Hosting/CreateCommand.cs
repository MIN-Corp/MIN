using MIN.Cli.Contracts.Attributes;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Services.Contracts.Interfaces.Lifecycle;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Transport.Contracts.Models;

namespace MIN.Cli.Commands.Hosting;

/// <summary>
/// Команда запуска хостинга комнаты
/// </summary>
public class CreateCommand : ICliCommand
{
    private readonly static string usage = CliArgsBinder.BuildUsage(typeof(CreateArgs));
    private readonly IRoomLifecycleManager lifecycle;
    private readonly IRoomStore roomStore;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="CreateCommand"/>
    /// </summary>
    public CreateCommand(IRoomLifecycleManager lifecycle,
        IRoomStore roomStore,
        IRoomSelection selection,
        IConsole console)
    {
        this.lifecycle = lifecycle;
        this.roomStore = roomStore;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "create";

    string ICliCommand.Description => "Создать комнату";

    string ICliCommand.Usage => usage;

    async Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        var a = CliArgsBinder.Bind<CreateArgs>(args);

        if (a.Port is < 0 or > ushort.MaxValue)
        {
            throw new CliArgsException($"Порт должен быть в диапазоне 0..{ushort.MaxValue}");
        }

        if (a.MaximumParticipants is < 0)
        {
            throw new CliArgsException("Максимум участников должен быть 0 (без лимита) или положительным числом");
        }

        var roomInfo = new RoomInfo
        {
            Name = a.Name,
            MaximumParticipants = a.MaximumParticipants ?? 8
        };

        var preferredPort = a.Port ?? (ushort)Math.Min(5550 + roomStore.GetAllRooms().Count(r => r.IsOnline), ushort.MaxValue);

        var networkOptions = new NetworkOptions
        {
            PrefferredPort = (ushort)preferredPort,
            EnableLocalDiscovery = false,
        };

        var room = await lifecycle.StartHostingAsync(roomInfo, networkOptions, a.Password, ct);
        selection.SetRoom(room.Id);
        console.WriteLine($"Комната \"{room.Name}\" (id: {room.Id}) запущена: {string.Join(", ", room.ConnectionAddresses.Select(e => e.GetAddress()))}");
    }

    private sealed class CreateArgs
    {
        /// <summary>
        /// Название комнаты
        /// </summary>
        [CliOption("name", Required = true, Meta = "имя", Description = "Название комнаты")]
        public string Name { get; init; } = null!;

        /// <summary>
        /// Предпочитаемый порт
        /// </summary>
        [CliOption("port", Meta = "N", Description = "Предпочитаемый TCP порт (по умолчанию 5550, при занятости берётся следующий)")]
        public int? Port { get; init; }

        /// <summary>
        /// Пароль комнаты
        /// </summary>
        [CliOption("password", Meta = "пароль", Description = "Пароль комнаты")]
        public string? Password { get; init; }

        /// <summary>
        /// Лимит участников
        /// </summary>
        [CliOption("max", Meta = "N", Description = "Максимум участников (0 — без лимита)")]
        public int? MaximumParticipants { get; init; }
    }
}
