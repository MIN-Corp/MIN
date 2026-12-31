using FluentAssertions;
using MIN.Cli.Commands.Roles;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Services.Contracts.Interfaces.Roles;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Registries.Interfaces;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Roles;

/// <summary>
/// Тесты команд grant и revoke
/// </summary>
public class GrantRevokeCommandTests
{
    private readonly Mock<IRoleService> roleService = new();
    private readonly Mock<IRoomStore> roomStore = new();
    private readonly Mock<IRoomConnectionRegistry> connectionRegistry = new();
    private readonly RoomSelection selection = new();
    private readonly FakeConsole console = new();

    private (Room Room, Participant Bob) SetupRoom(bool hosting = true)
    {
        var host = new Participant { Name = "Alice" };
        var bob = new Participant { Name = "Bob" };
        var room = new Room { Name = "Комната", CurrentParticipants = [host, bob] };

        selection.SetRoom(room.Id);
        var captured = room;
        roomStore.Setup(s => s.TryGetRoom(captured.Id, out captured)).Returns(true);
        roomStore.Setup(s => s.GetRoomHostParticipantId(captured.Id)).Returns(host.Id);
        connectionRegistry.Setup(r => r.IsHosting(captured.Id)).Returns(hosting);

        return (room, bob);
    }

    /// <summary>
    /// grant выдаёт роль администратора выбранному участнику
    /// </summary>
    [Fact]
    public async Task GrantShouldAssignAdminRole()
    {
        // Arrange
        var (room, bob) = SetupRoom();
        roleService
            .Setup(s => s.SetRoleAsync(room.Id, bob.Id, ParticipantRole.Admin, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var grant = CreateGrantCommand();

        // Act
        await grant.ExecuteAsync(["Bob", "admin"], CancellationToken.None);

        // Assert
        roleService.Verify(s => s.SetRoleAsync(room.Id, bob.Id, ParticipantRole.Admin, It.IsAny<CancellationToken>()), Times.Once);
        console.Output.Should().Contain("теперь администратор");
    }

    /// <summary>
    /// revoke возвращает участнику роль Member
    /// </summary>
    [Fact]
    public async Task RevokeShouldResetRoleToMember()
    {
        // Arrange
        var (room, bob) = SetupRoom();
        roleService
            .Setup(s => s.SetRoleAsync(room.Id, bob.Id, ParticipantRole.Member, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var revoke = CreateRevokeCommand();

        // Act
        await revoke.ExecuteAsync(["Bob"], CancellationToken.None);

        // Assert
        roleService.Verify(s => s.SetRoleAsync(room.Id, bob.Id, ParticipantRole.Member, It.IsAny<CancellationToken>()), Times.Once);
        console.Output.Should().Contain("больше не администратор");
    }

    /// <summary>
    /// Роль выдаётся только на хостинговой комнате
    /// </summary>
    [Fact]
    public async Task GrantShouldRejectWhenNotHosting()
    {
        // Arrange
        SetupRoom(hosting: false);
        var grant = CreateGrantCommand();

        // Act
        await grant.ExecuteAsync(["Bob", "admin"], CancellationToken.None);

        // Assert
        roleService.Verify(s => s.SetRoleAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<ParticipantRole>(), It.IsAny<CancellationToken>()), Times.Never);
        console.Output.Should().Contain("не являетесь хостом");
    }

    /// <summary>
    /// Известна только роль admin
    /// </summary>
    [Fact]
    public async Task GrantShouldRejectUnknownRole()
    {
        // Arrange
        SetupRoom();
        var grant = CreateGrantCommand();

        // Act
        var act = () => grant.ExecuteAsync(["Bob", "moderator"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*admin*");
    }

    /// <summary>
    /// Хосту нельзя выдать или отозвать роль
    /// </summary>
    [Fact]
    public async Task HostShouldBeExcluded()
    {
        // Arrange
        SetupRoom();

        // Act + Assert
        await CreateGrantCommand().Invoking(c => c.ExecuteAsync(["Alice", "admin"], CancellationToken.None))
            .Should().ThrowAsync<CliArgsException>().WithMessage("*полными правами*");
        await CreateRevokeCommand().Invoking(c => c.ExecuteAsync(["Alice"], CancellationToken.None))
            .Should().ThrowAsync<CliArgsException>().WithMessage("*хоста*");

        roleService.Verify(s => s.SetRoleAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<ParticipantRole>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Неуспешный SetRole приводит к сообщению о неудаче
    /// </summary>
    [Fact]
    public async Task GrantShouldReportFailureWhenServiceReturnsFalse()
    {
        // Arrange
        var (room, bob) = SetupRoom();
        roleService
            .Setup(s => s.SetRoleAsync(room.Id, bob.Id, ParticipantRole.Admin, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        var grant = CreateGrantCommand();

        // Act
        await grant.ExecuteAsync(["Bob", "admin"], CancellationToken.None);

        // Assert
        console.Output.Should().Contain("Не удалось выдать роль");
    }

    private ICliCommand CreateGrantCommand()
        => new GrantCommand(roleService.Object, roomStore.Object, connectionRegistry.Object, selection, console);

    private ICliCommand CreateRevokeCommand()
        => new RevokeCommand(roleService.Object, roomStore.Object, connectionRegistry.Object, selection, console);
}
