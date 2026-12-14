using FluentAssertions;
using MIN.Cli.Commands.Hosting;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Services.Contracts.Interfaces.Lifecycle;
using MIN.Core.Transport.Contracts.Models;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Hosting;

/// <summary>
/// Тесты <see cref="CreateCommand"/>
/// </summary>
public class CreateCommandTests
{
    private readonly Mock<IRoomLifecycleManager> lifecycle = new();
    private readonly RoomSelection selection = new();
    private readonly FakeConsole console = new();

    private ICliCommand CreateCommand() => new CreateCommand(lifecycle.Object, selection, console);

    private void SetupHosting(Room hosted) =>
        lifecycle.Setup(s => s.StartHostingAsync(It.IsAny<RoomInfo>(), It.IsAny<NetworkOptions>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Room(hosted) { ConnectionAddresses = [] });

    /// <summary>
    /// Создание должно использовать значения по умолчанию: порт 5550, лимит 8, без локального discovery
    /// </summary>
    [Fact]
    public async Task ExecuteShouldCreateRoomWithDefaults()
    {
        var hosted = new Room { Name = "MinChess" };
        SetupHosting(hosted);

        await CreateCommand().ExecuteAsync(["--name", "MinChess"], CancellationToken.None);

        lifecycle.Verify(s => s.StartHostingAsync(
            It.Is<RoomInfo>(ri => ri.Name == "MinChess" && ri.MaximumParticipants == 8),
            It.Is<NetworkOptions>(no => no.PrefferredPort == 5550 && !no.EnableLocalDiscovery),
            null,
            It.IsAny<CancellationToken>()), Times.Once);
        selection.CurrentRoomId.Should().Be(hosted.Id);
    }

    /// <summary>
    /// Явный порт должен попадать в сетевые настройки
    /// </summary>
    [Fact]
    public async Task ExecuteShouldUseExplicitPort()
    {
        SetupHosting(new Room { Name = "MinChess" });

        await CreateCommand().ExecuteAsync(["--name", "MinChess", "--port", "7000"], CancellationToken.None);

        lifecycle.Verify(s => s.StartHostingAsync(
            It.IsAny<RoomInfo>(),
            It.Is<NetworkOptions>(no => no.PrefferredPort == 7000),
            It.IsAny<string?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Явный лимит участников должен попадать в комнату
    /// </summary>
    [Fact]
    public async Task ExecuteShouldUseExplicitMaximumParticipants()
    {
        SetupHosting(new Room { Name = "MinChess" });

        await CreateCommand().ExecuteAsync(["--name", "MinChess", "--max", "15"], CancellationToken.None);

        lifecycle.Verify(s => s.StartHostingAsync(
            It.Is<RoomInfo>(ri => ri.MaximumParticipants == 15),
            It.IsAny<NetworkOptions>(),
            It.IsAny<string?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Пароль должен передаваться движку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldPassPassword()
    {
        SetupHosting(new Room { Name = "MinChess" });

        await CreateCommand().ExecuteAsync(["--name", "MinChess", "--password", "secret"], CancellationToken.None);

        lifecycle.Verify(s => s.StartHostingAsync(
            It.IsAny<RoomInfo>(), It.IsAny<NetworkOptions>(), "secret", It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Создание без имени должно быть отклонено
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailWithoutName()
    {
        // Act
        var act = () => CreateCommand().ExecuteAsync([], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*name*");
        lifecycle.Verify(s => s.StartHostingAsync(It.IsAny<RoomInfo>(), It.IsAny<NetworkOptions>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Порт вне диапазона должен быть отклонён
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnInvalidPort()
    {
        // Act
        var act = () => CreateCommand().ExecuteAsync(["--name", "MinChess", "--port", "70000"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*Порт*");
        lifecycle.Verify(s => s.StartHostingAsync(It.IsAny<RoomInfo>(), It.IsAny<NetworkOptions>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
