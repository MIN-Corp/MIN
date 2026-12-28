using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Models;
using MIN.Core.Stores.Contracts.Registries.Interfaces;
using Moq;

namespace MIN.Cli.Tests.Fixtures;

/// <summary>
/// Общая фикстура команд: сторы, фабрика, реестр, выбор, консоль, личность
/// </summary>
public sealed class CommandFixture
{
    /// <summary>
    /// Стор комнат
    /// </summary>
    public Mock<IRoomStore> RoomStore { get; } = new();

    /// <summary>
    /// Фабрика контекстов комнат
    /// </summary>
    public Mock<IRoomFactory> RoomFactory { get; } = new();

    /// <summary>
    /// Реестр подключений
    /// </summary>
    public Mock<IRoomConnectionRegistry> Registry { get; } = new();

    /// <summary>
    /// Промпт условий использования
    /// </summary>
    public Mock<ITermsGate> TermsGate { get; } = new();

    /// <summary>
    /// Хранилище принятия правил комнат
    /// </summary>
    public Mock<IRoomRulesAcceptanceStore> RulesStore { get; } = new();

    /// <summary>
    /// Выбор текущей комнаты
    /// </summary>
    public RoomSelection Selection { get; } = new();

    /// <summary>
    /// Консоль
    /// </summary>
    public FakeConsole Console { get; } = new();

    /// <summary>
    /// Личность теста
    /// </summary>
    public Participant Self { get; } = new() { Name = "Хост" };

    /// <summary>
    /// Сервис личности
    /// </summary>
    public Mock<IIdentityService> Identity { get; } = new();

    /// <summary>
    /// Создать фикстуру
    /// </summary>
    public CommandFixture()
    {
        Identity.Setup(s => s.SelfParticipant).Returns(Self);
        TermsGate.Setup(s => s.EnsureAcceptedAsync(It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
    }

    /// <summary>
    /// Создать комнату; hosted=true — хостом являемся мы
    /// </summary>
    public Room CreateRoom(string name = "Min", bool online = false, bool hosted = true)
    {
        var host = hosted ? Self : new Participant { Name = "Удалённый хост" };
        return new Room
        {
            Name = name,
            IsOnline = online,
            HostParticipant = new ParticipantInfo { Id = host.Id, Name = host.Name },
        };
    }

    /// <summary>
    /// Зарегистрировать комнаты в сторе
    /// </summary>
    public void SetupRooms(params Room[] rooms)
    {
        RoomStore.Setup(s => s.GetAllRooms()).Returns(rooms);

        foreach (var room in rooms)
        {
            var current = room;
            RoomStore.Setup(s => s.TryGetRoom(current.Id, out current)).Returns(true);
            RoomStore.Setup(s => s.GetRoomHostParticipantId(current.Id)).Returns(current.HostParticipant.Id);
        }
    }

    /// <summary>
    /// Зарегистрировать контекст комнаты с сообщениями; возвращает контекст для statics-тестов
    /// </summary>
    public RoomContext SetupContext(Guid roomId, params IMessage[] messages)
    {
        var messageStore = new Mock<IMessageStore>();
        messageStore.Setup(s => s.GetRecentHistory(It.IsAny<int>())).Returns(messages);
        messageStore.Setup(s => s.GetHistory(null, null)).Returns(messages);
        var services = new Mock<IServiceProvider>();
        services.Setup(sp => sp.GetService(typeof(IMessageStore))).Returns(messageStore.Object);
        services.Setup(sp => sp.GetService(typeof(IParticipantStore))).Returns(Mock.Of<IParticipantStore>());
        services.Setup(sp => sp.GetService(typeof(IParticipantConnectionRegistry))).Returns(Mock.Of<IParticipantConnectionRegistry>());
        services.Setup(sp => sp.GetService(typeof(ISubRoomManager))).Returns(Mock.Of<ISubRoomManager>());
        var context = new RoomContext(roomId, services.Object);
        RoomFactory.Setup(f => f.GetOrCreateContext(roomId)).Returns(context);
        RoomFactory.Setup(f => f.GetRoomContext(roomId)).Returns(context);
        return context;
    }
}
