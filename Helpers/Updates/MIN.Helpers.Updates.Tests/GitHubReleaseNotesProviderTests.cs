using System.Net;
using FluentAssertions;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Helpers.Updates.Contracts.Interfaces;
using MIN.Helpers.Updates.Contracts.Models;
using MIN.Helpers.Updates.GitHub;
using Moq;
using Moq.Protected;
using Xunit;

namespace MIN.Helpers.Updates.Tests;

/// <summary>
/// Тесты на <see cref="GitHubReleaseNotesProvider"/>
/// </summary>
public class GitHubReleaseNotesProviderTests
{
    private readonly Mock<ILoggerProvider> logger = new();

    /// <summary>
    /// Описание релиза парсится из ответа GitHub API
    /// </summary>
    [Fact]
    public async Task GetReleaseInfoShouldParseNotesAndUrl()
    {
        // Arrange
        const string json = """{"tag_name":"v2.5.0","body":"Список изменений","html_url":"https://github.com/MIN-Corp/MIN/releases/tag/v2.5.0"}""";
        var provider = new GitHubReleaseNotesProvider(logger.Object, CreateHttpClient(json, HttpStatusCode.OK));

        // Act
        var info = await ((IReleaseNotesProvider)provider).GetReleaseInfoAsync(new GitHubUpdateSourceConfig("MIN-Corp", "MIN"), "2.5.0", CancellationToken.None);

        // Assert
        info.Notes.Should().Be("Список изменений");
        info.Url.Should().Be("https://github.com/MIN-Corp/MIN/releases/tag/v2.5.0");
    }

    /// <summary>
    /// Отсутствие релиза возвращает пустой результат
    /// </summary>
    [Fact]
    public async Task GetReleaseInfoShouldReturnEmptyWhenReleaseNotFound()
    {
        // Arrange
        var provider = new GitHubReleaseNotesProvider(logger.Object, CreateHttpClient("Not Found", HttpStatusCode.NotFound));

        // Act
        var info = await ((IReleaseNotesProvider)provider).GetReleaseInfoAsync(new GitHubUpdateSourceConfig("MIN-Corp", "MIN"), "9.9.9", CancellationToken.None);

        // Assert
        info.Notes.Should().BeNull();
        info.Url.Should().BeNull();
    }

    /// <summary>
    /// Ошибка сети возвращает пустой результат
    /// </summary>
    [Fact]
    public async Task GetReleaseInfoShouldReturnEmptyOnNetworkError()
    {
        // Arrange
        var handler = new Mock<HttpMessageHandler>();
        handler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("offline"));
        var provider = new GitHubReleaseNotesProvider(logger.Object, new HttpClient(handler.Object));

        // Act
        var info = await ((IReleaseNotesProvider)provider).GetReleaseInfoAsync(new GitHubUpdateSourceConfig("MIN-Corp", "MIN"), "2.5.0", CancellationToken.None);

        // Assert
        info.Notes.Should().BeNull();
        info.Url.Should().BeNull();
    }

    private static HttpClient CreateHttpClient(string content, HttpStatusCode statusCode)
    {
        var handler = new Mock<HttpMessageHandler>();
        handler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage(statusCode) { Content = new StringContent(content) });
        return new HttpClient(handler.Object);
    }
}
