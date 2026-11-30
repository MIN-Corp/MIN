using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Contracts.Messages;
using MIN.Core.Messaging.RoomRelated;
using MIN.Core.Messaging.Stateless.RoomRelated.Messages;
using MIN.Core.Services.Contracts.Interfaces.Messaging;
using MIN.Core.Services.Contracts.Interfaces.Moderation;
using MIN.Core.Services.Moderation;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Models;
using MIN.Core.Stores.Contracts.Registries.Interfaces;
using MIN.Core.Stores.Registries;
using MIN.Core.Stores.Services;
using MIN.Tests.Common;
using Moq;
using Xunit;

namespace MIN.Core.Services.Tests.Moderation;

/// <summary>
/// Тесты автоматического скашивания истории
/// </summary>
public class HistoryTrimServiceTests : IDisposable
{
    private readonly TestRoomFactory rooms = new();
    private readonly IRoomStore roomStore;
    private readonly IRoomConnectionRegistry registry = new RoomConnectionRegistry();
    private readonly Mock<IMessageRouter> router = new();
    private readonly TestIdentityService identity = new();
    private readonly IHistoryTrimService service;
    private readonly Guid roomId = Guid.NewGuid();

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="HistoryTrimServiceTests"/>
    /// </summary>
    public HistoryTrimServiceTests()
    {
        roomStore = new RoomStore(rooms.Factory);
        identity.SelfParticipant = new Participant { Name = "Хост" };
        service = new HistoryTrimService(roomStore, rooms.Factory, registry, router.Object, identity, new TestLoggerProvider());

        roomStore.Register(new Room
        {
            Id = roomId,
            Name = "Комната",
            HostParticipant = new ParticipantInfo { Id = Guid.NewGuid(), Name = "Хост" },
            Limits = new RoomLimits { MaxHistoryMessages = 3 },
        });
        registry.RegisterServerConnection(roomId, null);
    }

    /// <inheritdoc />
    public void Dispose() => rooms.Dispose();

    /// <summary>
    /// При превышении лимита самые старые сообщения уходят на удаление
    /// </summary>
    [Fact]
    public async Task TrimShouldRouteDeleteOfOldestMessages()
    {
        // Arrange
        var context = rooms.Factory.GetOrCreateContext(roomId);
        var addedIds = AddTextMessages(context, 5);

        // Act
        await service.TrimIfNeededAsync(roomId);

        // Assert
        router.Verify(r => r.RouteAsync(It.Is<MessageDeleteMessage>(m => m.MessageIdToDelete == addedIds[0]),
            roomId, identity.SelfParticipant.Id, It.IsAny<CancellationToken>(), It.IsAny<IEnumerable<Guid>?>()), Times.Once);
        router.Verify(r => r.RouteAsync(It.Is<MessageDeleteMessage>(m => m.MessageIdToDelete == addedIds[1]),
            roomId, identity.SelfParticipant.Id, It.IsAny<CancellationToken>(), It.IsAny<IEnumerable<Guid>?>()), Times.Once);
        router.Verify(r => r.RouteAsync(It.Is<MessageDeleteMessage>(m => m.MessageIdToDelete == addedIds[2]),
            roomId, identity.SelfParticipant.Id, It.IsAny<CancellationToken>(), It.IsAny<IEnumerable<Guid>?>()), Times.Never);
        router.Verify(r => r.RouteAsync(It.IsAny<MessageDeleteMessage>(), It.IsAny<Guid>(), It.IsAny<Guid>(),
            It.IsAny<CancellationToken>(), It.IsAny<IEnumerable<Guid>?>()), Times.Exactly(2));
    }

    /// <summary>
    /// В пределах лимита удалений нет
    /// </summary>
    [Fact]
    public async Task TrimShouldNotRouteWhenWithinLimit()
    {
        // Arrange
        AddTextMessages(rooms.Factory.GetOrCreateContext(roomId), 3);

        // Act
        await service.TrimIfNeededAsync(roomId);

        // Assert
        router.Verify(r => r.RouteAsync(It.IsAny<MessageDeleteMessage>(), It.IsAny<Guid>(), It.IsAny<Guid>(),
            It.IsAny<CancellationToken>(), It.IsAny<IEnumerable<Guid>?>()), Times.Never);
    }

    /// <summary>
    /// У отключённого лимита (0) удалений нет
    /// </summary>
    [Fact]
    public async Task TrimShouldNotRouteWhenLimitDisabled()
    {
        // Arrange
        roomStore.GetRoom(roomId).Limits = new RoomLimits { MaxHistoryMessages = 0 };
        AddTextMessages(rooms.Factory.GetOrCreateContext(roomId), 5);

        // Act
        await service.TrimIfNeededAsync(roomId);

        // Assert
        router.Verify(r => r.RouteAsync(It.IsAny<MessageDeleteMessage>(), It.IsAny<Guid>(), It.IsAny<Guid>(),
            It.IsAny<CancellationToken>(), It.IsAny<IEnumerable<Guid>?>()), Times.Never);
    }

    /// <summary>
    /// Не скашиваемые типы сообщений (системные) не удаляются
    /// </summary>
    [Fact]
    public async Task TrimShouldSkipNonTrimmableMessages()
    {
        // Arrange
        var roomContext = rooms.Factory.GetOrCreateContext(roomId);
        var addedIds = AddTextMessages(roomContext, 3);
        var systemMessage = new SystemTextMessage { Content = "системное" };
        roomContext.Messages.AddMessage(systemMessage);

        // Act
        await service.TrimIfNeededAsync(roomId);

        // Assert
        router.Verify(r => r.RouteAsync(It.Is<MessageDeleteMessage>(m => m.MessageIdToDelete == addedIds[0]),
            roomId, identity.SelfParticipant.Id, It.IsAny<CancellationToken>(), It.IsAny<IEnumerable<Guid>?>()), Times.Once);
        router.Verify(r => r.RouteAsync(It.Is<MessageDeleteMessage>(m => m.MessageIdToDelete == systemMessage.Id),
            roomId, identity.SelfParticipant.Id, It.IsAny<CancellationToken>(), It.IsAny<IEnumerable<Guid>?>()), Times.Never);
        router.Verify(r => r.RouteAsync(It.IsAny<MessageDeleteMessage>(), It.IsAny<Guid>(), It.IsAny<Guid>(),
            It.IsAny<CancellationToken>(), It.IsAny<IEnumerable<Guid>?>()), Times.Once);
    }

    /// <summary>
    /// На клиентской стороне скашивание не выполняется
    /// </summary>
    [Fact]
    public async Task TrimShouldNotRouteWhenNotHosting()
    {
        // Arrange
        registry.UnregisterServerConnection(roomId);
        registry.RegisterClientConnection(roomId, Guid.NewGuid());
        AddTextMessages(rooms.Factory.GetOrCreateContext(roomId), 5);

        // Act
        await service.TrimIfNeededAsync(roomId);

        // Assert
        router.Verify(r => r.RouteAsync(It.IsAny<MessageDeleteMessage>(), It.IsAny<Guid>(), It.IsAny<Guid>(),
            It.IsAny<CancellationToken>(), It.IsAny<IEnumerable<Guid>?>()), Times.Never);
    }

    /// <summary>
    /// Добавить текстовые сообщения фиктивного типа
    /// </summary>
    /// <remarks>
    /// Фиктивное сообщение несёт тег <see cref="MessageTypeTag.ChatTextMessage"/>, чтобы не зависеть
    /// от модуля Chat в тестах Core
    /// </remarks>
    private static List<Guid> AddTextMessages(RoomContext context, int count)
    {
        var ids = new List<Guid>();
        for (var i = 0; i < count; i++)
        {
            var message = new FakeTrimmableMessage { SenderId = Guid.NewGuid() };
            context.Messages.AddMessage(message);
            ids.Add(message.Id);
        }

        return ids;
    }

    /// <summary>
    /// Фиктивное сообщение, подлежащее скашиванию
    /// </summary>
    private sealed class FakeTrimmableMessage : BaseMessage
    {
        /// <inheritdoc />
        public override MessageTypeTag TypeTag => MessageTypeTag.ChatTextMessage;
    }
}
