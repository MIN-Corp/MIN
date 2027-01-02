using FluentAssertions;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Events;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Messaging.Stateless.RoomRelated.ParticipantRelated;
using MIN.Core.Services.Contracts.Interfaces.Messaging;
using MIN.Core.Services.Contracts.Interfaces.Persistence;
using MIN.Core.Services.Contracts.Interfaces.Roles;
using MIN.Core.Services.Roles;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Services;
using MIN.Tests.Common;
using Moq;
using Xunit;

namespace MIN.Core.Services.Tests.Roles;

/// <summary>
/// Тесты на <see cref="MIN.Core.Services.Roles.RoleService"/>
/// </summary>
public class RoleServiceTests
{
    private readonly TestRoomFactory rooms = new();
    private readonly Mock<IRoomPersistenceService> persistence = new();
    private readonly Mock<IMessageRouter> router = new();
    private readonly Mock<IEventBus> eventBus = new();
    private readonly Mock<IIdentityService> identity = new();
    private readonly IRoomStore roomStore;
    private readonly IRoleService service;
    private readonly Guid hostId = Guid.NewGuid();

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="RoleServiceTests"/>
    /// </summary>
    public RoleServiceTests()
    {
        identity.Setup(x => x.SelfParticipant).Returns(new ParticipantInfo { Id = hostId, Name = "Хост" });
        roomStore = new RoomStore(rooms.Factory);
        service = new RoleService(roomStore, rooms.Factory, persistence.Object, router.Object, identity.Object, eventBus.Object);
    }

    /// <summary>
    /// Создать комнату и добавить в неё участника
    /// </summary>
    private (Room Room, Guid ParticipantId) CreateRoomWithParticipant()
    {
        var room = new Room
        {
            Name = "Комната",
            HostParticipant = new ParticipantInfo { Id = hostId, Name = "Хост" },
            MaximumParticipants = 10,
        };
        roomStore.Register(room);

        var context = rooms.Factory.GetOrCreateContext(room.Id);
        var participant = new Participant(new ParticipantInfo { Id = Guid.NewGuid(), Name = "Вася" });
        context.Participants.AddParticipant(participant);

        return (room, participant.Id);
    }

    /// <summary>
    /// Назначение админа обновляет словарь ролей, копию участника и рассылает обновление
    /// </summary>
    [Fact]
    public async Task SetRoleAdminShouldUpdateStateAndBroadcast()
    {
        // Arrange
        var (room, participantId) = CreateRoomWithParticipant();

        // Act
        var result = await service.SetRoleAsync(room.Id, participantId, ParticipantRole.Admin);

        // Assert
        result.Should().BeTrue();
        room.LocalRoomSettings.ParticipantRoles[participantId].Should().Be(ParticipantRole.Admin);
        rooms.Factory.GetRoomContext(room.Id)!.Participants.GetParticipantById(participantId)
            .Role.Should().Be(ParticipantRole.Admin);
        persistence.Verify(p => p.MarkDirty(room.Id), Times.Once);

        router.Verify(r => r.RouteAsync(
                It.Is<ParticipantUpdatedMessage>(m => m.NewParticipant.Id == participantId
                    && m.NewParticipant.Role == ParticipantRole.Admin),
                room.Id,
                hostId,
                It.IsAny<CancellationToken>(),
                It.IsAny<IEnumerable<Guid>?>()),
            Times.Once);

        eventBus.Verify(e => e.PublishAsync(
                It.Is<ParticipantRoleChangedEvent>(ev => ev.ParticipantId == participantId
                    && ev.NewRole == ParticipantRole.Admin),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>
    /// GetRole для участника без роли возвращает Member
    /// </summary>
    [Fact]
    public void GetRoleShouldReturnMemberByDefault()
    {
        // Arrange
        var (room, participantId) = CreateRoomWithParticipant();

        // Act
        var role = service.GetRole(room.Id, participantId);

        // Assert
        role.Should().Be(ParticipantRole.Member);
    }

    /// <summary>
    /// SetRole возвращает false для неизвестной комнаты или участника
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SetRoleShouldReturnFalseForUnknownRoomOrParticipant(bool knownRoom)
    {
        // Arrange
        if (knownRoom)
        {
            CreateRoomWithParticipant();
        }

        // Act
        var result = await service.SetRoleAsync(knownRoom ? roomStore.GetAllRooms().First().Id : Guid.NewGuid(), Guid.NewGuid(), ParticipantRole.Admin);

        // Assert
        result.Should().BeFalse();
        router.Verify(r => r.RouteAsync(It.IsAny<ParticipantUpdatedMessage>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>(), It.IsAny<IEnumerable<Guid>?>()), Times.Never);
    }

    /// <summary>
    /// Смена роли на Member удаляет запись из словаря
    /// </summary>
    [Fact]
    public async Task SetRoleMemberShouldRemoveFromDictionary()
    {
        // Arrange
        var (room, participantId) = CreateRoomWithParticipant();
        await service.SetRoleAsync(room.Id, participantId, ParticipantRole.Admin);

        // Act
        var result = await service.SetRoleAsync(room.Id, participantId, ParticipantRole.Member);

        // Assert
        result.Should().BeTrue();
        room.LocalRoomSettings.ParticipantRoles.Should().BeEmpty();
        rooms.Factory.GetRoomContext(room.Id)!.Participants.GetParticipantById(participantId)
            .Role.Should().Be(ParticipantRole.Member);
    }

    /// <summary>
    /// Повторная установка той же роли не рассылает обновление
    /// </summary>
    [Fact]
    public async Task SetRoleSameRoleShouldBeNoOp()
    {
        // Arrange
        var (room, participantId) = CreateRoomWithParticipant();
        await service.SetRoleAsync(room.Id, participantId, ParticipantRole.Admin);

        // Act
        var result = await service.SetRoleAsync(room.Id, participantId, ParticipantRole.Admin);

        // Assert
        result.Should().BeTrue();
        persistence.Verify(p => p.MarkDirty(room.Id), Times.Once);
        router.Verify(r => r.RouteAsync(It.IsAny<ParticipantUpdatedMessage>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>(), It.IsAny<IEnumerable<Guid>?>()), Times.Once);
    }
}
