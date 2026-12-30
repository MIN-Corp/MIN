using System.Collections.Concurrent;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Helpers.Contracts.Models.Enums;
using MIN.Helpers.Updates.Contracts.Interfaces;
using MIN.Helpers.Updates.Contracts.Models;
using MIN.Helpers.Updates.Velopack.Interfaces;
using Velopack;

namespace MIN.Helpers.Updates.Velopack.Services;

/// <inheritdoc cref="IUpdateService"/>
public class VelopackUpdateService : IUpdateService
{
    private readonly UpdateSourceConfig sourceConfig;
    private readonly IUpdateManagerFactory managerFactory;
    private readonly IReleaseNotesProvider releaseNotesProvider;
    private readonly ILoggerProvider logger;
    private readonly ConcurrentDictionary<string, UpdateInfo> updateInfos = [];

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="VelopackUpdateService"/>
    /// </summary>
    public VelopackUpdateService(UpdateSourceConfig sourceConfig,
        IUpdateManagerFactory managerFactory,
        IReleaseNotesProvider releaseNotesProvider,
        ILoggerProvider logger)
    {
        this.sourceConfig = sourceConfig;
        this.managerFactory = managerFactory;
        this.releaseNotesProvider = releaseNotesProvider;
        this.logger = logger;
    }

    async Task<UpdateCheckResult> IUpdateService.CheckForUpdatesAsync(CancellationToken cancellationToken)
    {
        try
        {
            var manager = managerFactory.Create(sourceConfig);
            if (!manager.IsInstalled)
            {
                logger.Log("Авто обновление недоступно: приложение не установлено через установщик MIN", LogLevel.Information, typeof(VelopackUpdateService));
                return new UpdateCheckResult { IsSupported = false };
            }

            var updateInfo = await manager.CheckForUpdatesAsync();
            cancellationToken.ThrowIfCancellationRequested();
            if (updateInfo is null)
            {
                logger.Log("Обновлений нет", LogLevel.Information, typeof(VelopackUpdateService));
                return new UpdateCheckResult();
            }

            var version = updateInfo.TargetFullRelease.Version.ToString();
            updateInfos[version] = updateInfo;
            logger.Log($"Доступно обновление: {version}", LogLevel.Information, typeof(VelopackUpdateService));
            var release = await releaseNotesProvider.GetReleaseInfoAsync(sourceConfig, version, cancellationToken);

            return new UpdateCheckResult
            {
                IsUpdateAvailable = true,
                LatestVersion = version,
                ReleaseNotes = release.Notes ?? updateInfo.TargetFullRelease.NotesMarkdown,
                ReleaseUrl = release.Url
            };
        }
        catch (OperationCanceledException)
        {
            logger.Log("Проверка обновлений отменена", LogLevel.Information, typeof(VelopackUpdateService));
            throw;
        }
        catch (Exception ex)
        {
            logger.Log($"Ошибка проверки обновлений: {ex}", LogLevel.Error, typeof(VelopackUpdateService));
            return new UpdateCheckResult { Error = ex.Message };
        }
    }

    async Task IUpdateService.DownloadUpdatesAsync(UpdateCheckResult update, Action<int>? progress, CancellationToken cancellationToken)
    {
        var manager = managerFactory.Create(sourceConfig);
        var info = GetInfo(update);
        logger.Log($"Загрузка обновления {info.TargetFullRelease.Version}...", LogLevel.Information, typeof(VelopackUpdateService));
        await manager.DownloadUpdatesAsync(info, progress, cancellationToken);
        logger.Log($"Обновление {info.TargetFullRelease.Version} загружено", LogLevel.Information, typeof(VelopackUpdateService));
    }

    void IUpdateService.ApplyUpdatesAndRestart(UpdateCheckResult update)
    {
        var manager = managerFactory.Create(sourceConfig);
        var info = GetInfo(update);
        logger.Log($"Применение обновления {info.TargetFullRelease.Version} с перезапуском...", LogLevel.Information, typeof(VelopackUpdateService));
        manager.ApplyUpdatesAndRestart(info.TargetFullRelease);
    }

    private UpdateInfo GetInfo(UpdateCheckResult update)
        => update.LatestVersion is not null && updateInfos.TryGetValue(update.LatestVersion, out var info)
            ? info
            : throw new InvalidOperationException("Обновление не найдено. Сначала выполните проверку обновлений.");
}
