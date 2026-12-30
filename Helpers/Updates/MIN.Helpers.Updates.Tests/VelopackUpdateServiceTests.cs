using FluentAssertions;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Helpers.Updates.Contracts.Constants;
using MIN.Helpers.Updates.Contracts.Interfaces;
using MIN.Helpers.Updates.Contracts.Models;
using MIN.Helpers.Updates.Velopack.Interfaces;
using MIN.Helpers.Updates.Velopack.Services;
using Moq;
using Velopack;
using Xunit;

namespace MIN.Helpers.Updates.Tests;

/// <summary>
/// Тесты на <see cref="VelopackUpdateService"/>
/// </summary>
public class VelopackUpdateServiceTests
{
    private readonly static UpdateInfo updateInfo = new(new VelopackAsset { Version = SemanticVersion.Parse("2.5.0") }, false);

    private readonly Mock<IVelopackUpdateManager> manager = new();
    private readonly Mock<IReleaseNotesProvider> releaseNotesProvider = new();
    private readonly Mock<ILoggerProvider> logger = new();

    /// <summary>
    /// Неподдерживаемая установка возвращает IsSupported = false
    /// </summary>
    [Fact]
    public async Task CheckForUpdatesShouldReturnNotSupportedWhenAppNotInstalled()
    {
        // Arrange
        manager.SetupGet(m => m.IsInstalled).Returns(false);
        var service = CreateService();

        // Act
        var result = await ((IUpdateService)service).CheckForUpdatesAsync(CancellationToken.None);

        // Assert
        result.IsSupported.Should().BeFalse();
        result.IsUpdateAvailable.Should().BeFalse();
    }

    /// <summary>
    /// Отсутствие обновлений возвращает пустой результат
    /// </summary>
    [Fact]
    public async Task CheckForUpdatesShouldReturnEmptyWhenNoUpdateAvailable()
    {
        // Arrange
        manager.SetupGet(m => m.IsInstalled).Returns(true);
        manager.Setup(m => m.CheckForUpdatesAsync()).ReturnsAsync((UpdateInfo?)null);
        var service = CreateService();

        // Act
        var result = await ((IUpdateService)service).CheckForUpdatesAsync(CancellationToken.None);

        // Assert
        result.IsUpdateAvailable.Should().BeFalse();
        result.LatestVersion.Should().BeNull();
    }

    /// <summary>
    /// Доступное обновление маппится вместе с описанием релиза
    /// </summary>
    [Fact]
    public async Task CheckForUpdatesShouldReturnUpdateWithReleaseInfo()
    {
        // Arrange
        manager.SetupGet(m => m.IsInstalled).Returns(true);
        manager.Setup(m => m.CheckForUpdatesAsync()).ReturnsAsync(updateInfo);
        releaseNotesProvider
            .Setup(p => p.GetReleaseInfoAsync(It.IsAny<UpdateSourceConfig>(), "2.5.0", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReleaseInfo { Notes = "Что нового", Url = "https://github.com/MIN-Corp/MIN/releases/tag/v2.5.0" });
        var service = CreateService();

        // Act
        var result = await ((IUpdateService)service).CheckForUpdatesAsync(CancellationToken.None);

        // Assert
        result.IsUpdateAvailable.Should().BeTrue();
        result.LatestVersion.Should().Be("2.5.0");
        result.ReleaseNotes.Should().Be("Что нового");
        result.ReleaseUrl.Should().Be("https://github.com/MIN-Corp/MIN/releases/tag/v2.5.0");
    }

    /// <summary>
    /// При пустом описании релиза используются заметки из пакета
    /// </summary>
    [Fact]
    public async Task CheckForUpdatesShouldFallBackToAssetNotes()
    {
        // Arrange
        var asset = new VelopackAsset { Version = SemanticVersion.Parse("2.5.0"), NotesMarkdown = "Заметки из пакета" };
        manager.SetupGet(m => m.IsInstalled).Returns(true);
        manager.Setup(m => m.CheckForUpdatesAsync()).ReturnsAsync(new UpdateInfo(asset, false));
        releaseNotesProvider
            .Setup(p => p.GetReleaseInfoAsync(It.IsAny<UpdateSourceConfig>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReleaseInfo());
        var service = CreateService();

        // Act
        var result = await ((IUpdateService)service).CheckForUpdatesAsync(CancellationToken.None);

        // Assert
        result.ReleaseNotes.Should().Be("Заметки из пакета");
    }

    /// <summary>
    /// Исключение при проверке возвращает результат с ошибкой
    /// </summary>
    [Fact]
    public async Task CheckForUpdatesShouldReturnErrorOnException()
    {
        // Arrange
        manager.SetupGet(m => m.IsInstalled).Returns(true);
        manager.Setup(m => m.CheckForUpdatesAsync()).ThrowsAsync(new HttpRequestException("offline"));
        var service = CreateService();

        // Act
        var result = await ((IUpdateService)service).CheckForUpdatesAsync(CancellationToken.None);

        // Assert
        result.IsUpdateAvailable.Should().BeFalse();
        result.Error.Should().Be("offline");
    }

    /// <summary>
    /// Скачивание без предварительной проверки обновления выбрасывает исключение
    /// </summary>
    [Fact]
    public async Task DownloadUpdatesShouldThrowWhenUpdateNotChecked()
    {
        // Arrange
        manager.SetupGet(m => m.IsInstalled).Returns(true);
        var service = CreateService();
        var update = new UpdateCheckResult { LatestVersion = "9.9.9", IsUpdateAvailable = true };

        // Act
        var act = async () => await ((IUpdateService)service).DownloadUpdatesAsync(update, null, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    /// <summary>
    /// Скачивание передаёт данные обновления и прогресс в менеджер
    /// </summary>
    [Fact]
    public async Task DownloadUpdatesShouldPassUpdateInfoAndProgress()
    {
        // Arrange
        Action<int>? progress = null;
        manager.SetupGet(m => m.IsInstalled).Returns(true);
        manager.Setup(m => m.CheckForUpdatesAsync()).ReturnsAsync(updateInfo);
        var service = CreateService();
        await ((IUpdateService)service).CheckForUpdatesAsync(CancellationToken.None);
        var update = new UpdateCheckResult { LatestVersion = "2.5.0" };

        // Act
        await ((IUpdateService)service).DownloadUpdatesAsync(update, progress, CancellationToken.None);

        // Assert
        manager.Verify(m => m.DownloadUpdatesAsync(updateInfo, progress, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Применение обновления перезапускает приложение через менеджер
    /// </summary>
    [Fact]
    public async Task ApplyUpdatesAndRestartShouldApplyVersion()
    {
        // Arrange
        manager.SetupGet(m => m.IsInstalled).Returns(true);
        manager.Setup(m => m.CheckForUpdatesAsync()).ReturnsAsync(updateInfo);
        var service = CreateService();
        await ((IUpdateService)service).CheckForUpdatesAsync(CancellationToken.None);
        var update = new UpdateCheckResult { LatestVersion = "2.5.0" };

        // Act
        ((IUpdateService)service).ApplyUpdatesAndRestart(update);

        // Assert
        manager.Verify(m => m.ApplyUpdatesAndRestart(
            It.Is<VelopackAsset>(a => a.Version.ToString() == "2.5.0")), Times.Once);
    }

    private VelopackUpdateService CreateService()
    {
        var factory = new Mock<IUpdateManagerFactory>();
        factory.Setup(f => f.Create(It.IsAny<UpdateSourceConfig>())).Returns(manager.Object);
        return new VelopackUpdateService(
            new GitHubUpdateSourceConfig(UpdatesConstants.GitHubOwner, UpdatesConstants.GitHubRepo),
            factory.Object,
            releaseNotesProvider.Object,
            logger.Object);
    }
}
