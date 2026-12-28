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
    private readonly CommandFixture fixture = new();
    private readonly Mock<IRoomLifecycleManager> lifecycle = new();

    private ICliCommand CreateCommand() =>
        new CreateCommand(lifecycle.Object, fixture.RoomStore.Object, fixture.Selection, fixture.Console, fixture.TermsGate.Object);

    private void SetupHosting(Room hosted) =>
        lifecycle.Setup(s => s.StartHostingAsync(It.IsAny<RoomInfo>(), It.IsAny<NetworkOptions>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Room(hosted) { ConnectionAddresses = [] });

    /// <summary>
    /// Создание должно использовать значения по умолчанию: порт 5550, лимит 8, без локального discovery
    /// </summary>
    [Fact]
    public async Task ExecuteShouldCreateRoomWithDefaults()
    {
        var hosted = fixture.CreateRoom("MinChess");
        fixture.RoomStore.Setup(s => s.GetAllRooms()).Returns([]);
        SetupHosting(hosted);

        await CreateCommand().ExecuteAsync(["--name", "MinChess"], CancellationToken.None);

        lifecycle.Verify(s => s.StartHostingAsync(
            It.Is<RoomInfo>(ri => ri.Name == "MinChess" && ri.MaximumParticipants == 8),
            It.Is<NetworkOptions>(no => no.PrefferredPort == 5550 && !no.EnableLocalDiscovery),
            null,
            It.IsAny<CancellationToken>()), Times.Once);
        fixture.Selection.CurrentRoomId.Should().Be(hosted.Id);
    }

    /// <summary>
    /// Порт должен предварительно сдвигаться на число уже запущенных комнат
    /// </summary>
    [Fact]
    public async Task ExecuteShouldPrefillNextPortByOnlineRoomsCount()
    {
        fixture.SetupRooms(
            fixture.CreateRoom("A", online: true),
            fixture.CreateRoom("B", online: true),
            fixture.CreateRoom("C", online: false));
        SetupHosting(fixture.CreateRoom("MinChess"));

        await CreateCommand().ExecuteAsync(["--name", "MinChess"], CancellationToken.None);

        lifecycle.Verify(s => s.StartHostingAsync(
            It.IsAny<RoomInfo>(),
            It.Is<NetworkOptions>(no => no.PrefferredPort == 5552),
            It.IsAny<string?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Явный порт должен попадать в сетевые настройки
    /// </summary>
    [Fact]
    public async Task ExecuteShouldUseExplicitPort()
    {
        fixture.RoomStore.Setup(s => s.GetAllRooms()).Returns([]);
        SetupHosting(fixture.CreateRoom("MinChess"));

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
        fixture.RoomStore.Setup(s => s.GetAllRooms()).Returns([]);
        SetupHosting(fixture.CreateRoom("MinChess"));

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
        fixture.RoomStore.Setup(s => s.GetAllRooms()).Returns([]);
        SetupHosting(fixture.CreateRoom("MinChess"));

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

    /// <summary>
    /// Нулевой лимит участников должен означать комнату без лимита
    /// </summary>
    [Fact]
    public async Task ExecuteShouldUseZeroMaximumParticipants()
    {
        fixture.RoomStore.Setup(s => s.GetAllRooms()).Returns([]);
        SetupHosting(fixture.CreateRoom("MinChess"));

        await CreateCommand().ExecuteAsync(["--name", "MinChess", "--max", "0"], CancellationToken.None);

        lifecycle.Verify(s => s.StartHostingAsync(
            It.Is<RoomInfo>(ri => ri.MaximumParticipants == 0),
            It.IsAny<NetworkOptions>(),
            It.IsAny<string?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Отрицательный лимит участников должен быть отклонён
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnNegativeMaximumParticipants()
    {
        // Act
        var act = () => CreateCommand().ExecuteAsync(["--name", "MinChess", "--max", "-1"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*Максимум участников*");
        lifecycle.Verify(s => s.StartHostingAsync(It.IsAny<RoomInfo>(), It.IsAny<NetworkOptions>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Без принятых условий хостинг не запускается
    /// </summary>
    [Fact]
    public async Task ExecuteShouldNotHostWhenTermsDeclined()
    {
        // Arrange
        fixture.TermsGate.Setup(s => s.EnsureAcceptedAsync(It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // Act
        await CreateCommand().ExecuteAsync(["--name", "MinChess"], CancellationToken.None);

        // Assert
        fixture.TermsGate.Verify(s => s.EnsureAcceptedAsync(false, It.IsAny<CancellationToken>()), Times.Once);
        lifecycle.Verify(s => s.StartHostingAsync(It.IsAny<RoomInfo>(), It.IsAny<NetworkOptions>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
        fixture.Selection.CurrentRoomId.Should().BeNull();
    }

    /// <summary>
    /// Флаг --accept-terms должен передаваться гейту
    /// </summary>
    [Fact]
    public async Task ExecuteShouldPassAcceptTermsFlagToGate()
    {
        // Arrange
        fixture.RoomStore.Setup(s => s.GetAllRooms()).Returns([]);
        SetupHosting(fixture.CreateRoom("MinChess"));

        // Act
        await CreateCommand().ExecuteAsync(["--name", "MinChess", "--accept-terms"], CancellationToken.None);

        // Assert
        fixture.TermsGate.Verify(s => s.EnsureAcceptedAsync(true, It.IsAny<CancellationToken>()), Times.Once);
        lifecycle.Verify(s => s.StartHostingAsync(It.IsAny<RoomInfo>(), It.IsAny<NetworkOptions>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
