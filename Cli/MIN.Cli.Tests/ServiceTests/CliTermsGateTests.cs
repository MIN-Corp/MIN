using FluentAssertions;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Helpers.Contracts.Interfaces.SettingsServices;
using MIN.Helpers.Contracts.Texts;
using MIN.Helpers.Services;
using MIN.Tests.Common;
using Xunit;

namespace MIN.Cli.Tests.ServiceTests;

/// <summary>
/// Тесты на <see cref="CliTermsGate"/>
/// </summary>
public class CliTermsGateTests
{
    /// <summary>
    /// Ответ «да» принимает условия и сохраняет версию
    /// </summary>
    [Fact]
    public async Task EnsureAcceptedShouldSaveVersionOnYes()
    {
        // Arrange
        using var appData = new TestAppDataProvider();
        ISettingsProvider provider = new SettingsProvider(new FileSystemSettingsStorage(appData, new TestLoggerProvider()));
        var console = new FakeConsole("да");
        var gate = new CliTermsGate(console, provider);

        // Act
        var accepted = await gate.EnsureAcceptedAsync(autoAccept: false, CancellationToken.None);

        // Assert
        accepted.Should().BeTrue();
        provider.GetSettings().AcceptedTermsVersion.Should().Be(TermsConditions.Version);
        console.Output.Should().Contain("Перед использованием примите условия использования:");
        console.Output.Should().Contain("УСЛОВИЯ ИСПОЛЬЗОВАНИЯ ПРИЛОЖЕНИЯ «MIN»");
        console.Output.Should().Contain("Принимаете условия? (да/нет): ");
        console.Output.Should().Contain($"Условия приняты (версия {TermsConditions.Version})");
    }

    /// <summary>
    /// EOF ввода (null) считается отказом
    /// </summary>
    [Fact]
    public async Task EnsureAcceptedShouldDeclineOnEof()
    {
        // Arrange
        using var appData = new TestAppDataProvider();
        ISettingsProvider provider = new SettingsProvider(new FileSystemSettingsStorage(appData, new TestLoggerProvider()));
        var gate = new CliTermsGate(new FakeConsole(), provider);

        // Act
        var accepted = await gate.EnsureAcceptedAsync(autoAccept: false, CancellationToken.None);

        // Assert
        accepted.Should().BeFalse();
        provider.GetSettings().AcceptedTermsVersion.Should().Be(0);
    }

    /// <summary>
    /// AutoAccept принимает без вопроса
    /// </summary>
    [Fact]
    public async Task EnsureAcceptedShouldAutoAcceptWhenRequested()
    {
        // Arrange
        using var appData = new TestAppDataProvider();
        ISettingsProvider provider = new SettingsProvider(new FileSystemSettingsStorage(appData, new TestLoggerProvider()));
        var gate = new CliTermsGate(new FakeConsole(), provider);

        // Act
        var accepted = await gate.EnsureAcceptedAsync(autoAccept: true, CancellationToken.None);

        // Assert
        accepted.Should().BeTrue();
        provider.GetSettings().AcceptedTermsVersion.Should().Be(TermsConditions.Version);
    }
}
