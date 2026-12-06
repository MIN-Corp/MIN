using Microsoft.Extensions.DependencyInjection;
using MIN.Common.Mvc.Extensions;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Services;
using MIN.Core.Handlers.Contracts;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Services.Contracts.Interfaces.Messaging;
using MIN.Core.Streaming.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Services;
using MIN.FileTransfer.Handlers;
using MIN.FileTransfer.Services;
using MIN.FileTransfer.Services.Contracts.Interfaces;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Tests.Common;
using Moq;

namespace MIN.FileTransfer.Tests;

/// <summary>
/// DI-контейнер с настоящими обработчиками и сервисами FileTransfer и тестовыми зависимостями
/// </summary>
public sealed class FileTransferHandlerTestFactory : IDisposable
{
    private readonly ServiceProvider provider;
    private readonly TestRoomFactory rooms = new();
    private readonly TestIdentityDataPathProvider paths = new();

    /// <summary>
    /// Логгер
    /// </summary>
    public TestLoggerProvider Logger { get; } = new();

    /// <summary>
    /// Шина событий
    /// </summary>
    public IEventBus EventBus { get; }

    /// <summary>
    /// Хранилище комнат
    /// </summary>
    public IRoomStore RoomStore { get; }

    /// <summary>
    /// Хранилище файлов
    /// </summary>
    public IFileStorageService FileStorage { get; }

    /// <summary>
    /// Сервис координации передачи файлов
    /// </summary>
    public IFileTransferService FileTransferService { get; }

    /// <summary>
    /// Сервис квот на файлы
    /// </summary>
    public IFileQuotaService FileQuota { get; }

    /// <summary>
    /// Мок отправителя сообщений
    /// </summary>
    public Mock<IMessageSender> MessageSender { get; } = new();

    /// <summary>
    /// Мок маршрутизатора
    /// </summary>
    public Mock<IMessageRouter> Router { get; } = new();

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="FileTransferHandlerTestFactory"/>
    /// </summary>
    public FileTransferHandlerTestFactory()
    {
        EventBus = new InMemoryEventBus(Logger);
        RoomStore = new RoomStore(rooms.Factory);
        FileStorage = new FileStorageService(paths, Logger);
        FileTransferService = new FileTransferService(EventBus,
            new Mock<IChunkBufferAssembler>().Object,
            new Mock<IStreamManager>().Object,
            FileStorage, Logger);
        FileQuota = new FileQuotaService(FileStorage, EventBus, Logger);

        var services = new ServiceCollection();
        services.AddSingleton<ILoggerProvider>(Logger);
        services.AddSingleton(EventBus);
        services.AddSingleton(RoomStore);
        services.AddSingleton(FileStorage);
        services.AddSingleton(FileTransferService);
        services.AddSingleton(FileQuota);
        services.AddSingleton(MessageSender.Object);
        services.AddSingleton(Router.Object);
        services.RegisterMultipleInterfacesAssignableFromAnchor<IMessageHandler, IFileTransferHandlerAnchor>(ServiceLifetime.Singleton);
        provider = services.BuildServiceProvider();
    }

    /// <summary>
    /// Фабрика контекстов комнат
    /// </summary>
    public IRoomFactory RoomFactory => rooms.Factory;

    /// <summary>
    /// Путь к тестовым директориям identity
    /// </summary>
    public TestIdentityDataPathProvider Paths => paths;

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
        paths.Dispose();
    }
}
