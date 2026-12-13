using MIN.Cli.Contracts.Attributes;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Services.Contracts.Interfaces.Lifecycle;
using MIN.Core.Transport.Contracts.Models;

namespace MIN.Cli.Commands.Hosting;

/// <summary>
/// Команда запуска хостинга комнаты
/// </summary>
public class HostCommand : ICliCommand
{
    private readonly static string usage = CliArgsBinder.BuildUsage(typeof(HostArgs));
    private readonly IRoomLifecycleManager lifecycle;
    private readonly IRoomSelection selection;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="HostCommand"/>
    /// </summary>
    public HostCommand(IRoomLifecycleManager lifecycle,
        IRoomSelection selection,
        IConsole console)
    {
        this.lifecycle = lifecycle;
        this.selection = selection;
        this.console = console;
    }

    string ICliCommand.Name => "host";

    string ICliCommand.Description => "Запустить или создать комнату";

    string ICliCommand.Usage => usage;

    async Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        var a = CliArgsBinder.Bind<HostArgs>(args);

        if (a.Port is < 0 or > ushort.MaxValue)
        {
            throw new CliArgsException($"Порт должен быть в диапазоне 0..{ushort.MaxValue}");
        }

        var roomInfo = new RoomInfo { Name = a.Name };

        if (a.MaximumParticipants.HasValue)
        {
            roomInfo.MaximumParticipants = a.MaximumParticipants.Value;
        }

        var networkOptions = new NetworkOptions
        {
            PrefferredPort = (ushort)(a.Port ?? 5550),
            // EnableLocalDiscovery = false, // VPS: локальный UDP-broadcast бесполезен
        };

        var room = await lifecycle.StartHostingAsync(roomInfo, networkOptions, a.Password, ct);
        selection.SetRoom(room.Id);
        console.WriteLine($"Комната \"{room.Name}\" (id: {room.Id}) запущена: {string.Join(", ", room.ConnectionAddresses.Select(e => e.GetAddress()))}");
    }

    private sealed class HostArgs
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
        [CliOption("max", Meta = "N", Description = "Максимум участников")]
        public int? MaximumParticipants { get; init; }
    }
}
