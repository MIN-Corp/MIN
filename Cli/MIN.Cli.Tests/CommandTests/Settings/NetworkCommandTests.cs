using FluentAssertions;
using MIN.Cli.Commands.Settings;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Tests.Fixtures;
using MIN.Chat.Services.Contracts.Interfaces;
using MIN.Cli.Contracts.Interfaces;
using MIN.Core.Entities;
using MIN.Core.Services.Contracts.Interfaces.Helpers;
using MIN.Core.Transport.Contracts.Interfaces;
using MIN.Core.Transport.Contracts.Models;
using MIN.Discovery.Services.Contracts.Interfaces;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Settings;

/// <summary>
/// Тесты <see cref="NetworkCommand"/>
/// </summary>
public class NetworkCommandTests
{
    private readonly CommandFixture fixture = new();
    private readonly Mock<IRoomService> chatRoomService = new();
    private readonly Mock<IDiscoveryService> discoveryService = new();

    private ICliCommand CreateCommand() =>
        new NetworkCommand(chatRoomService.Object, discoveryService.Object, fixture.RoomStore.Object, fixture.Selection, fixture.Console);

    /// <summary>
    /// Создать хостовую комнату с сохранёнными сетевыми настройками
    /// </summary>
    private Room SetupRoom()
    {
        var room = fixture.CreateRoom("MinChess", online: true, hosted: true);
        room.LocalRoomSettings.NetworkOptions = new NetworkOptions { PrefferredPort = 5550 };
        room.ConnectionAddresses = [];
        fixture.SetupRooms(room);
        fixture.Selection.SetRoom(room.Id);
        return room;
    }

    /// <summary>
    /// Показ должен выводить порт, флаги и адреса
    /// </summary>
    [Fact]
    public async Task ExecuteShouldShowNetworkOptions()
    {
        SetupRoom();

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        fixture.Console.Output.Should().Contain("Предпочитаемый порт: 5550")
            .And.Contain("Локальное обнаружение: выкл")
            .And.Contain("Адреса:");
    }

    /// <summary>
    /// Смена порта должна передавать новые и старые настройки движку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldChangePort()
    {
        var room = SetupRoom();

        await CreateCommand().ExecuteAsync(["port", "7000"], CancellationToken.None);

        chatRoomService.Verify(s => s.UpdateNetworkOutOfSettings(
            It.Is<MIN.Core.Entities.Contracts.Models.RoomInfo>(ri => ri.Id == room.Id),
            It.Is<NetworkOptions>(no => no.PrefferredPort == 7000),
            It.IsAny<CancellationToken>()), Times.Once);
        discoveryService.Verify(s => s.ManageDiscoveryOutOfSettings(
            It.Is<MIN.Core.Entities.Contracts.Models.RoomInfo>(ri => ri.Id == room.Id),
            It.IsAny<IEnumerable<IEndpoint>>(),
            It.Is<NetworkOptions>(no => no.PrefferredPort == 7000),
            It.Is<NetworkOptions>(old => old.PrefferredPort == 5550),
            It.IsAny<CancellationToken>()), Times.Once);
        fixture.Console.Output.Should().Contain("обновлены").And.Contain("следующем запуске");
    }

    /// <summary>
    /// Локальное обнаружение должно переключаться
    /// </summary>
    [Fact]
    public async Task ExecuteShouldToggleDiscovery()
    {
        SetupRoom();

        await CreateCommand().ExecuteAsync(["discovery", "on"], CancellationToken.None);

        chatRoomService.Verify(s => s.UpdateNetworkOutOfSettings(
            It.IsAny<MIN.Core.Entities.Contracts.Models.RoomInfo>(),
            It.Is<NetworkOptions>(no => no.EnableLocalDiscovery),
            It.IsAny<CancellationToken>()), Times.Once);
        discoveryService.Verify(s => s.ManageDiscoveryOutOfSettings(
            It.IsAny<MIN.Core.Entities.Contracts.Models.RoomInfo>(),
            It.IsAny<IEnumerable<IEndpoint>>(),
            It.Is<NetworkOptions>(no => no.EnableLocalDiscovery),
            It.IsAny<NetworkOptions?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Нулевой порт должен отклоняться
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnInvalidPort()
    {
        SetupRoom();

        // Act
        var act = () => CreateCommand().ExecuteAsync(["port", "0"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*1..65535*");

        chatRoomService.Verify(s => s.UpdateNetworkOutOfSettings(
            It.IsAny<MIN.Core.Entities.Contracts.Models.RoomInfo>(),
            It.IsAny<NetworkOptions>(),
            It.IsAny<CancellationToken>()), Times.Never);

        discoveryService.Verify(s => s.ManageDiscoveryOutOfSettings(
            It.IsAny<MIN.Core.Entities.Contracts.Models.RoomInfo>(),
            It.IsAny<IEnumerable<IEndpoint>>(),
            It.IsAny<NetworkOptions>(),
            It.IsAny<NetworkOptions?>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Неизвестный ключ должен давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnUnknownKey()
    {
        SetupRoom();

        // Act
        var act = () => CreateCommand().ExecuteAsync(["wat"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*Неизвестный ключ*");
    }

    /// <summary>
    /// Без выбранной комнаты настройки не читаются
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHintWhenNoRoomSelected()
    {
        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        fixture.RoomStore.Verify(s => s.TryGetRoom(It.IsAny<Guid>(), out It.Ref<Room>.IsAny), Times.Never);
        fixture.Console.Output.Should().Contain("Комната не выбрана");
    }
}
