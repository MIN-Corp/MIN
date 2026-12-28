namespace MIN.Helpers.Updates.Contracts.Constants;

/// <summary>
/// Константы обновлений
/// </summary>
public static class UpdatesConstants
{
    /// <summary>
    /// Владелец GitHub-репозитория
    /// </summary>
    public const string GitHubOwner = "MIN-Corp";

    /// <summary>
    /// GitHub-репозиторий
    /// </summary>
    public const string GitHubRepo = "MIN";

    /// <summary>
    /// Ссылка на страницу последних релизов
    /// </summary>
    public static string ReleasesPageUrl => $"https://github.com/{GitHubOwner}/{GitHubRepo}/releases/latest";
}
