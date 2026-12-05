using Microsoft.Extensions.DependencyInjection;
using MIN.Common.Mvc.Extensions;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Handlers.Contracts;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Services.Contracts.Interfaces.Messaging;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Services;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Tests.Common;
using MIN.Voice.Handlers;
using MIN.Voice.Services.Contacts.Interfaces;
using Moq;

namespace MIN.Voice.Tests;

/// <summary>
/// DI-контейнер с настоящими обработчиками Voice и тестовыми зависимостями
/// </summary>
public sealed class VoiceHandlerTestFactory : IDisposable
{
    private readonly ServiceProvider provider;
    private readonly TestRoomFactory rooms = new();

    /// <summary>
    /// Хранилище комнат
    /// </summary>
    public IRoomStore RoomStore { get; }

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="VoiceHandlerTestFactory"/>
    /// </summary>
    public VoiceHandlerTestFactory()
    {
        RoomStore = new RoomStore(rooms.Factory);

        var services = new ServiceCollection();
        services.AddSingleton(RoomStore);
        services.AddSingleton(new Mock<ILoggerProvider>().Object);
        services.AddSingleton(new Mock<IEventBus>().Object);
        services.AddSingleton(new Mock<IIdentityService>().Object);
        services.AddSingleton(new Mock<IMessageSender>().Object);
        services.AddSingleton(new Mock<IMessageRouter>().Object);
        services.AddSingleton(new Mock<IVoiceCallStateService>().Object);
        services.AddSingleton(new Mock<IVoicePlaybackService>().Object);
        services.RegisterMultipleInterfacesAssignableFromAnchor<IMessageHandler, IVoiceHandlerAnchor>(ServiceLifetime.Singleton);
        provider = services.BuildServiceProvider();
    }

    /// <summary>
    /// Фабрика контекстов комнат
    /// </summary>
    public IRoomFactory RoomFactory => rooms.Factory;

    /// <summary>
    /// Первый обработчик указанного типа сообщения
    /// </summary>
    public IMessageHandler GetHandler(MessageTypeTag tag)
        => provider.GetServices<IMessageHandler>().First(h => h.HandledTypes.Contains(tag));

    /// <inheritdoc />
    public void Dispose()
    {
        provider.Dispose();
        rooms.Dispose();
    }
}
