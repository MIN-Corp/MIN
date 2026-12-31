using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Messaging.Stateless.RoomRelated.Admin;
using MIN.Core.Services.Contracts.Interfaces.Messaging;
using MIN.Core.Services.Contracts.Interfaces.Roles;
using MIN.Core.Services.Roles;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Services;
using MIN.Tests.Common;
using Moq;
using Xunit;

namespace MIN.Core.Services.Tests.Roles;

/// <summary>
/// Тесты на <see cref="MIN.Core.Services.Roles.AdminCommandService"/>
/// </summary>
public class AdminCommandServiceTests
{
    private readonly TestRoomFactory rooms = new();
    private readonly Mock<IMessageRouter> router = new();
    private readonly Mock<IIdentityService> identity = new();
    private readonly IRoomStore roomStore;
    private readonly IAdminCommandService service;
    private readonly Guid selfId = Guid.NewGuid();

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="AdminCommandServiceTests"/>
    /// </summary>
    public AdminCommandServiceTests()
    {
        identity.Setup(x => x.SelfParticipant).Returns(new ParticipantInfo { Id = selfId, Name = "Админ" });
        roomStore = new RoomStore(rooms.Factory);
        service = new AdminCommandService(router.Object, identity.Object, roomStore);
    }

    /// <summary>
    /// Команда отправляется приватно именно хосту
    /// </summary>
    [Fact]
    public async Task SendCommandShouldRoutePrivateMessageToHost()
    {
        // Arrange
        var hostId = Guid.NewGuid();
        var room = new Room
        {
            Name = "Комната",
            HostParticipant = new ParticipantInfo { Id = hostId, Name = "Хост" },
            MaximumParticipants = 10,
        };
        roomStore.Register(room);

        // Act
        await service.SendCommandAsync(room.Id, "kick Bob");

        // Assert
        router.Verify(r => r.RouteAsync(
                It.Is<AdminCommandMessage>(m => m.Command == "kick Bob"
                    && m.RecipientId == hostId
                    && m.SenderId == selfId),
                room.Id,
                selfId,
                It.IsAny<CancellationToken>(),
                It.IsAny<IEnumerable<Guid>?>()),
            Times.Once);
    }
}
