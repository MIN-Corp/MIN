using MIN.Helpers.Updates.Contracts.Models;

namespace MIN.Helpers.Updates.Contracts.Interfaces;

/// <summary>
/// Провайдер описания релиза
/// </summary>
public interface IReleaseNotesProvider
{
    /// <summary>
    /// Получить описание релиза по версии
    /// </summary>
    Task<ReleaseInfo> GetReleaseInfoAsync(UpdateSourceConfig source, string version, CancellationToken cancellationToken);
}
