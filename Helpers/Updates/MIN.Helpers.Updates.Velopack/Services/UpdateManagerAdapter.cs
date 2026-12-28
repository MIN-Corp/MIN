using MIN.Helpers.Updates.Velopack.Interfaces;
using Velopack;

namespace MIN.Helpers.Updates.Velopack.Services;

/// <inheritdoc cref="IVelopackUpdateManager"/>
public class UpdateManagerAdapter : IVelopackUpdateManager
{
    private readonly UpdateManager manager;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="UpdateManagerAdapter"/>
    /// </summary>
    public UpdateManagerAdapter(UpdateManager manager)
    {
        this.manager = manager;
    }

    /// <inheritdoc />
    public bool IsInstalled => manager.IsInstalled;

    /// <inheritdoc />
    public Task<UpdateInfo?> CheckForUpdatesAsync() => manager.CheckForUpdatesAsync();

    /// <inheritdoc />
    public Task DownloadUpdatesAsync(UpdateInfo updateInfo, Action<int>? progress, CancellationToken cancellationToken)
        => manager.DownloadUpdatesAsync(updateInfo, progress, cancellationToken);

    /// <inheritdoc />
    public void ApplyUpdatesAndRestart(VelopackAsset asset)
        => manager.ApplyUpdatesAndRestart(asset);
}
