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
/// Тесты <see cref="HostCommand"/>
/// </summary>
public class HostCommandTests
{
    private readonly CommandFixture fixture = new();
    private readonly Mock<IRoomLifecycleManager> lifecycle = new();

    private ICliCommand CreateCommand() =>
        new HostCommand(lifecycle.Object,
            fixture.RoomStore.Object,
            fixture.RoomFactory.Object,
            fixture.Identity.Object,
            fixture.Selection,
            fixture.Console,
            fixture.TermsGate.Object);

    private void SetupHosting(Room hosted) =>
        lifecycle.Setup(s => s.StartHostingAsync(It.IsAny<RoomInfo>(), It.IsAny<NetworkOptions>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Room(hosted) { ConnectionAddresses = [] });

    /// <summary>
    /// Host без аргумента должен запускать текущую комнату с сохранёнными настройками
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHostCurrentRoomKeepingSettings()
    {
        var room = fixture.CreateRoom("MinChess", online: false, hosted: true);
        room.LocalRoomSettings.NetworkOptions = new NetworkOptions { PrefferredPort = 5550 };
        fixture.Selection.SetRoom(room.Id);
        fixture.SetupRooms(room);
        SetupHosting(room);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        lifecycle.Verify(s => s.StartHostingAsync(
            It.Is<RoomInfo>(ri => ri.Id == room.Id && ri.Name == "MinChess"),
            It.Is<NetworkOptions>(no => no.PrefferredPort == 5550),
            null,
            It.IsAny<CancellationToken>()), Times.Once);
        fixture.Selection.CurrentRoomId.Should().Be(room.Id);
    }

    /// <summary>
    /// Запуск клиентской комнаты должен отклоняться
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnClientRoom()
    {
        var room = fixture.CreateRoom("ClientRoom", online: false, hosted: false);
        fixture.Selection.SetRoom(room.Id);
        fixture.SetupRooms(room);

        // Act
        var act = () => CreateCommand().ExecuteAsync([], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*не являетесь хостом*");
        lifecycle.Verify(s => s.StartHostingAsync(It.IsAny<RoomInfo>(), It.IsAny<NetworkOptions>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Host должен выбирать онлайн-комнату без повторного запуска
    /// </summary>
    [Fact]
    public async Task ExecuteShouldSelectAlreadyOnlineRoomWithoutHosting()
    {
        var room = fixture.CreateRoom("MinChess", online: true, hosted: true);
        fixture.SetupRooms(room);

        await CreateCommand().ExecuteAsync(["1"], CancellationToken.None);

        lifecycle.Verify(s => s.StartHostingAsync(It.IsAny<RoomInfo>(), It.IsAny<NetworkOptions>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
        fixture.Selection.CurrentRoomId.Should().Be(room.Id);
        fixture.Console.Output.Should().Contain("уже онлайн");
    }

    /// <summary>
    /// Явный пароль должен передаваться движку для замены
    /// </summary>
    [Fact]
    public async Task ExecuteShouldPassExplicitPassword()
    {
        var room = fixture.CreateRoom("MinChess", online: false, hosted: true);
        fixture.Selection.SetRoom(room.Id);
        fixture.SetupRooms(room);
        SetupHosting(room);

        await CreateCommand().ExecuteAsync(["--password", "новый"], CancellationToken.None);

        lifecycle.Verify(s => s.StartHostingAsync(
            It.IsAny<RoomInfo>(), It.IsAny<NetworkOptions>(), "новый", It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Порт должен переопределять сохранённый
    /// </summary>
    [Fact]
    public async Task ExecuteShouldOverridePort()
    {
        var room = fixture.CreateRoom("MinChess", online: false, hosted: true);
        fixture.Selection.SetRoom(room.Id);
        fixture.SetupRooms(room);
        SetupHosting(room);

        await CreateCommand().ExecuteAsync(["--port", "7000"], CancellationToken.None);

        lifecycle.Verify(s => s.StartHostingAsync(
            It.IsAny<RoomInfo>(),
            It.Is<NetworkOptions>(no => no.PrefferredPort == 7000),
            It.IsAny<string?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Без выбранной комнаты должна выводиться подсказка
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHintWhenNoRoomSelected()
    {
        fixture.RoomStore.Setup(s => s.GetAllRooms()).Returns([]);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        lifecycle.Verify(s => s.StartHostingAsync(It.IsAny<RoomInfo>(), It.IsAny<NetworkOptions>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
        fixture.Console.Output.Should().Contain("Комната не выбрана");
    }

    /// <summary>
    /// Без принятых условий комната не запускается
    /// </summary>
    [Fact]
    public async Task ExecuteShouldNotHostWhenTermsDeclined()
    {
        // Arrange
        fixture.TermsGate.Setup(s => s.EnsureAcceptedAsync(It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        var room = fixture.CreateRoom("MinChess", online: false, hosted: true);
        fixture.SetupRooms(room);

        // Act
        await CreateCommand().ExecuteAsync(["1"], CancellationToken.None);

        // Assert
        lifecycle.Verify(s => s.StartHostingAsync(It.IsAny<RoomInfo>(),
                It.IsAny<NetworkOptions>(),
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
        fixture.Selection.CurrentRoomId.Should().BeNull();
    }

    /// <summary>
    /// Флаг --accept-terms должен передаваться гейту
    /// </summary>
    [Fact]
    public async Task ExecuteShouldPassAcceptTermsFlagToGate()
    {
        // Arrange
        var room = fixture.CreateRoom("MinChess", online: false, hosted: true);
        fixture.Selection.SetRoom(room.Id);
        fixture.SetupRooms(room);
        SetupHosting(room);

        // Act
        await CreateCommand().ExecuteAsync(["--accept-terms"], CancellationToken.None);

        // Assert
        fixture.TermsGate.Verify(s => s.EnsureAcceptedAsync(true, It.IsAny<CancellationToken>()), Times.Once);
        lifecycle.Verify(s => s.StartHostingAsync(It.IsAny<RoomInfo>(),
            It.IsAny<NetworkOptions>(),
            It.IsAny<string?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }
}
