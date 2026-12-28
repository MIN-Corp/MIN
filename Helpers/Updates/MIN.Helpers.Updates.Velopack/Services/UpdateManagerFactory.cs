using MIN.Helpers.Updates.Contracts.Models;
using MIN.Helpers.Updates.Velopack.Interfaces;
using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace MIN.Helpers.Updates.Velopack.Services;

/// <inheritdoc cref="IUpdateManagerFactory"/>
public class UpdateManagerFactory : IUpdateManagerFactory
{
    private readonly IVelopackLocator? locator;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="UpdateManagerFactory"/>
    /// </summary>
    public UpdateManagerFactory(IVelopackLocator? locator = null)
    {
        this.locator = locator;
    }

    /// <inheritdoc />
    public IVelopackUpdateManager Create(UpdateSourceConfig config) => config switch
    {
        GitHubUpdateSourceConfig github => new UpdateManagerAdapter(
            new UpdateManager(
                new GithubSource(github.RepoUrl,
                    null,
                    false,
                    new UpdateFileDownloader()),
            locator: locator)),
        _ => throw new NotSupportedException($"Неизвестный источник обновлений: {config.GetType().Name}")
    };
}
