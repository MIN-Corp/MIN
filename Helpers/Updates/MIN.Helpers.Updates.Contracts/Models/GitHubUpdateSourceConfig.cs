namespace MIN.Helpers.Updates.Contracts.Models;

/// <summary>
/// GitHub как источник обновлений
/// </summary>
public sealed class GitHubUpdateSourceConfig(string owner, string repo) : UpdateSourceConfig
{
    /// <summary>
    /// Владелец репозитория
    /// </summary>
    public string Owner { get; } = owner;

    /// <summary>
    /// Репозиторий
    /// </summary>
    public string Repo { get; } = repo;

    /// <summary>
    /// Ссылка на репозиторий
    /// </summary>
    public string RepoUrl => $"https://github.com/{Owner}/{Repo}";
}
