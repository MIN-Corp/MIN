using Velopack;

namespace MIN.Helpers.Updates.Velopack.Interfaces;

/// <summary>
/// Абстракция над менеджером обновлений Velopack
/// </summary>
public interface IVelopackUpdateManager
{
    /// <summary>
    /// Установлено ли приложение через установщик Velopack
    /// </summary>
    bool IsInstalled { get; }

    /// <summary>
    /// Проверить наличие обновлений
    /// </summary>
    Task<UpdateInfo?> CheckForUpdatesAsync();

    /// <summary>
    /// Скачать обновление
    /// </summary>
    Task DownloadUpdatesAsync(UpdateInfo updateInfo, Action<int>? progress, CancellationToken cancellationToken);

    /// <summary>
    /// Применить обновление и перезапустить приложение
    /// </summary>
    void ApplyUpdatesAndRestart(VelopackAsset asset);
}
