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
    /// Название приложения для заголовка User-Agent HTTP-запросов
    /// </summary>
    public const string UserAgentProduct = "MIN-Desktop-App";

    /// <summary>
    /// Таймаут HTTP-запросов к GitHub API, в секундах
    /// </summary>
    public const int HttpTimeoutSeconds = 15;

    /// <summary>
    /// Ссылка на страницу последних релизов
    /// </summary>
    public static string ReleasesPageUrl => $"https://github.com/{GitHubOwner}/{GitHubRepo}/releases/latest";
}
