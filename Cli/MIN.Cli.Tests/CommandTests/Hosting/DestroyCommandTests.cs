using FluentAssertions;
using MIN.Cli.Commands.Hosting;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Core.Entities;
using MIN.Core.Services.Contracts.Interfaces.Lifecycle;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Hosting;

/// <summary>
/// Тесты <see cref="DestroyCommand"/>
/// </summary>
public class DestroyCommandTests
{
    private readonly CommandFixture fixture = new();
    private readonly Mock<IRoomLifecycleManager> lifecycle = new();

    private ICliCommand CreateCommand() =>
        new DestroyCommand(lifecycle.Object, fixture.RoomStore.Object, fixture.RoomFactory.Object, fixture.Registry.Object, fixture.Selection, fixture.Identity.Object, fixture.Console);

    /// <summary>
    /// Хостовая онлайн-комната должна удаляться через ForgetHostingAsync
    /// </summary>
    [Fact]
    public async Task ExecuteShouldDestroyHostedRoomByIndex()
    {
        var room = fixture.CreateRoom("MinChess", online: true, hosted: true);
        fixture.Selection.SetRoom(room.Id);
        fixture.SetupRooms(room);

        await CreateCommand().ExecuteAsync(["1"], CancellationToken.None);

        lifecycle.Verify(s => s.ForgetHostingAsync(room.Id), Times.Once);
        lifecycle.Verify(s => s.ForgetRoomAsync(It.IsAny<Guid>(), It.IsAny<Guid>()), Times.Never);
        fixture.Selection.CurrentRoomId.Should().BeNull();
        fixture.Console.Output.Should().Contain("MinChess").And.Contain("уничтожена");
    }

    /// <summary>
    /// Офлайн-хостовая комната должна удаляться тем же путём
    /// </summary>
    [Fact]
    public async Task ExecuteShouldDestroyOfflineHostRoom()
    {
        var room = fixture.CreateRoom("MinChess", online: false, hosted: true);
        fixture.SetupRooms(room);

        await CreateCommand().ExecuteAsync(["1"], CancellationToken.None);

        lifecycle.Verify(s => s.ForgetHostingAsync(room.Id), Times.Once);
    }

    /// <summary>
    /// Без аргумента должна удаляться текущая комната
    /// </summary>
    [Fact]
    public async Task ExecuteShouldDestroyCurrentRoomWithoutTarget()
    {
        var room = fixture.CreateRoom("MinChess", online: true, hosted: true);
        fixture.Selection.SetRoom(room.Id);
        fixture.SetupRooms(room);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        lifecycle.Verify(s => s.ForgetHostingAsync(room.Id), Times.Once);
    }

    /// <summary>
    /// Онлайн-клиентская комната должна удаляться через ForgetRoomAsync с живым подключением
    /// </summary>
    [Fact]
    public async Task ExecuteShouldDestroyOnlineClientRoomViaForgetRoom()
    {
        var room = fixture.CreateRoom("ClientRoom", online: true, hosted: false);
        fixture.SetupRooms(room);
        var connectionId = Guid.NewGuid();
        fixture.Registry.Setup(s => s.TryGetClientConnectionIdByRoomId(room.Id, out connectionId)).Returns(true);

        await CreateCommand().ExecuteAsync(["1"], CancellationToken.None);

        lifecycle.Verify(s => s.ForgetRoomAsync(room.Id, connectionId), Times.Once);
        lifecycle.Verify(s => s.ForgetHostingAsync(It.IsAny<Guid>()), Times.Never);
    }

    /// <summary>
    /// Офлайн-клиентская комната должна удаляться мгновенно без подключения
    /// </summary>
    [Fact]
    public async Task ExecuteShouldDestroyOfflineClientRoomInstantly()
    {
        var room = fixture.CreateRoom("ClientRoom", online: false, hosted: false);
        fixture.SetupRooms(room);

        await CreateCommand().ExecuteAsync(["1"], CancellationToken.None);

        lifecycle.Verify(s => s.ForgetRoomAsync(room.Id, Guid.Empty), Times.Once);
    }

    /// <summary>
    /// Выбор должен сбрасываться только при удалении текущей комнаты
    /// </summary>
    [Fact]
    public async Task ExecuteShouldKeepSelectionWhenOtherRoomDestroyed()
    {
        var current = fixture.CreateRoom("MinChess", online: true, hosted: true);
        var other = fixture.CreateRoom("Other", online: false, hosted: true);
        fixture.Selection.SetRoom(current.Id);
        fixture.SetupRooms(current, other);

        await CreateCommand().ExecuteAsync(["2"], CancellationToken.None);

        fixture.Selection.CurrentRoomId.Should().Be(current.Id);
    }

    /// <summary>
    /// Без выбранной комнаты и цели должна выводиться подсказка
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHintWhenNoRoomAndNoTarget()
    {
        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        lifecycle.Verify(s => s.ForgetHostingAsync(It.IsAny<Guid>()), Times.Never);
        lifecycle.Verify(s => s.ForgetRoomAsync(It.IsAny<Guid>(), It.IsAny<Guid>()), Times.Never);
        fixture.Console.Output.Should().Contain("Комната не выбрана");
    }

    /// <summary>
    /// Неизвестная цель должна давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnUnknownTarget()
    {
        fixture.SetupRooms(fixture.CreateRoom("MinChess"));

        // Act
        var act = () => CreateCommand().ExecuteAsync(["Ghost"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*Комната не найдена*");
        lifecycle.Verify(s => s.ForgetHostingAsync(It.IsAny<Guid>()), Times.Never);
    }
}
