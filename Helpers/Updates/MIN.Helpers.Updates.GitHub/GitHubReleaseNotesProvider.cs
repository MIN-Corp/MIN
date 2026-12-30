using System.Net;
using System.Text.Json;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Helpers.Contracts.Models.Enums;
using MIN.Helpers.Updates.Contracts.Interfaces;
using MIN.Helpers.Updates.Contracts.Models;

namespace MIN.Helpers.Updates.GitHub;

/// <inheritdoc cref="IReleaseNotesProvider"/>
public class GitHubReleaseNotesProvider : IReleaseNotesProvider
{
    private const string ApiUrl = "https://api.github.com/repos/{owner}/{repo}/releases/tags/{tag}";

    private readonly ILoggerProvider logger;
    private readonly HttpClient httpClient;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="GitHubReleaseNotesProvider"/>
    /// </summary>
    public GitHubReleaseNotesProvider(ILoggerProvider logger, HttpClient httpClient)
    {
        this.logger = logger;
        this.httpClient = httpClient;
    }

    async Task<ReleaseInfo> IReleaseNotesProvider.GetReleaseInfoAsync(UpdateSourceConfig source, string version, CancellationToken cancellationToken)
    {
        if (source is not GitHubUpdateSourceConfig config)
        {
            return new ReleaseInfo();
        }

        foreach (var tag in new[] { $"v{version}", version })
        {
            try
            {
                var url = ApiUrl.Replace("{owner}", config.Owner).Replace("{repo}", config.Repo).Replace("{tag}", tag);
                var response = await httpClient.GetAsync(url, cancellationToken);
                if (response.StatusCode != HttpStatusCode.OK)
                {
                    continue;
                }

                var json = await response.Content.ReadAsStringAsync(cancellationToken);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                return new ReleaseInfo
                {
                    Notes = root.TryGetProperty("body", out var body) ? body.GetString() : null,
                    Url = root.TryGetProperty("html_url", out var htmlUrl) ? htmlUrl.GetString() : null
                };
            }
            catch (Exception ex)
            {
                logger.Log($"Ошибка получения описания релиза: {ex.Message}", LogLevel.Error, typeof(GitHubReleaseNotesProvider));
            }
        }

        return new ReleaseInfo();
    }
}
