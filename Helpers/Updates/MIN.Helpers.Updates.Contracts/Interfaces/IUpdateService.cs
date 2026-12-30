using MIN.Helpers.Updates.Contracts.Models;

namespace MIN.Helpers.Updates.Contracts.Interfaces;

/// <summary>
/// Сервис по обновлениям
/// </summary>
public interface IUpdateService
{
    /// <summary>
    /// Проверить наличие обновлений
    /// </summary>
    Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Скачать доступное обновление
    /// </summary>
    Task DownloadUpdatesAsync(UpdateCheckResult update, Action<int>? progress, CancellationToken cancellationToken);

    /// <summary>
    /// Применить скачанное обновление и перезапустить приложение
    /// </summary>
    void ApplyUpdatesAndRestart(UpdateCheckResult update);
}
