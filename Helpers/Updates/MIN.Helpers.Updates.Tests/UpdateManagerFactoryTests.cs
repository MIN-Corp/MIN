using FluentAssertions;
using MIN.Helpers.Updates.Contracts.Constants;
using MIN.Helpers.Updates.Contracts.Models;
using MIN.Helpers.Updates.Velopack.Services;
using Velopack.Locators;
using Xunit;

namespace MIN.Helpers.Updates.Tests;

/// <summary>
/// Тесты на <see cref="UpdateManagerFactory"/>
/// </summary>
public class UpdateManagerFactoryTests
{
    private readonly UpdateManagerFactory factory =
        new(new TestVelopackLocator("MIN", "2.4.3", Path.Combine(Path.GetTempPath(), "MIN", "VelopackTest")));

    /// <summary>
    /// Для GitHub-источника создаётся менеджер
    /// </summary>
    [Fact]
    public void CreateShouldReturnManagerForGitHubSource()
    {
        // Act
        var manager = factory.Create(new GitHubUpdateSourceConfig(UpdatesConstants.GitHubOwner, UpdatesConstants.GitHubRepo));

        // Assert
        manager.Should().NotBeNull();
    }

    /// <summary>
    /// Неизвестный источник вызывает NotSupportedException
    /// </summary>
    [Fact]
    public void CreateShouldThrowForUnknownSource()
    {
        // Act
        var act = () => factory.Create(new UnknownUpdateSourceConfig());

        // Assert
        act.Should().Throw<NotSupportedException>();
    }

    private sealed class UnknownUpdateSourceConfig : UpdateSourceConfig;
}
