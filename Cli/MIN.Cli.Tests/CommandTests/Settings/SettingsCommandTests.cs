using FluentAssertions;
using MIN.Cli.Commands.Settings;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Stores.Contracts.Interfaces;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Settings;

/// <summary>
/// Тесты <see cref="SettingsCommand"/>
/// </summary>
public class SettingsCommandTests
{
    private readonly Mock<IRoomStore> roomStore = new();
    private readonly RoomSelection selection = new();
    private readonly FakeConsole console = new();

    private ICliCommand CreateCommand() => new SettingsCommand(roomStore.Object, selection, console);

    /// <summary>
    /// Настройки должны выводиться с лимитами
    /// </summary>
    [Fact]
    public async Task ExecuteShouldShowRoomSettings()
    {
        var room = new Room
        {
            Name = "MinChess",
            HostParticipant = new ParticipantInfo { Name = "Alice" },
            HasPassword = true,
            MaximumParticipants = 8,
            Limits = new RoomLimits { MaxHistoryMessages = 2000, SlowModeSeconds = 0, CallsAllowed = true },
        };
        selection.SetRoom(room.Id);
        var current = room;
        roomStore.Setup(s => s.TryGetRoom(current.Id, out current)).Returns(true);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        console.Output.Should()
            .Contain("MinChess")
            .And.Contain("Пароль: установлен")
            .And.Contain("Лимит участников: 8")
            .And.Contain("history")
            .And.Contain("0 (нет)")
            .And.Contain("вкл");
    }

    /// <summary>
    /// Без пароля должно выводиться отсутствие
    /// </summary>
    [Fact]
    public async Task ExecuteShouldShowMissingPassword()
    {
        var room = new Room
        {
            Name = "MinChess",
            HostParticipant = new ParticipantInfo { Name = "Alice" },
            HasPassword = false,
            Limits = new RoomLimits(),
        };
        selection.SetRoom(room.Id);
        var current = room;
        roomStore.Setup(s => s.TryGetRoom(current.Id, out current)).Returns(true);

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        console.Output.Should().Contain("Пароль: нет");
    }

    /// <summary>
    /// Без выбранной комнаты настройки не читаются
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHintWhenNoRoomSelected()
    {
        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        roomStore.Verify(s => s.TryGetRoom(It.IsAny<Guid>(), out It.Ref<Room>.IsAny), Times.Never);
        console.Output.Should().Contain("Комната не выбрана");
    }
}
