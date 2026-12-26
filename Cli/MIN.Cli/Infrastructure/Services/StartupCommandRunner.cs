using MIN.Core.Services.Contracts.Interfaces.Persistence;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Helpers.Contracts.Models.Enums;

namespace MIN.Cli.Infrastructure.Services;

/// <summary>
/// Исполнитель команды автозапуска из переменной окружения MIN_CLI_STARTUP
/// </summary>
public class StartupCommandRunner
{
    private readonly CommandRouter router;
    private readonly IRoomPersistenceService persistenceService;
    private readonly ILoggerProvider logger;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="StartupCommandRunner"/>
    /// </summary>
    public StartupCommandRunner(CommandRouter router,
        IRoomPersistenceService persistenceService,
        ILoggerProvider logger)
    {
        this.router = router;
        this.persistenceService = persistenceService;
        this.logger = logger;
    }

    /// <summary>
    /// Дождаться загрузки комнат и выполнить команду автозапуска, если она задана
    /// </summary>
    public async Task ExecuteAsync(string? startupCommand, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(startupCommand))
        {
            return;
        }

        // Команды `host` требуют уже загруженные .mr файлы: загрузка идёт в
        // RoomPersistenceService.StartAsync, дожидаемся её завершения
        await persistenceService.GetLoadedRoomsAsync();

        try
        {
            await router.ExecuteAsync(startupCommand, ct);
            logger.Log($"Команда автозапуска выполнена: {startupCommand}");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.Log($"Ошибка команды автозапуска \"{startupCommand}\": {ex.Message}", LogLevel.Error);
        }
    }
}
