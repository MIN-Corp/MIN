using Microsoft.Extensions.DependencyInjection;
using MIN.Common.Mvc.Extensions;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Handlers.Contracts;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Services.Contracts.Interfaces.Messaging;
using MIN.Core.Services.Contracts.Interfaces.Persistence;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Services;
using MIN.FileTransfer.Handlers;
using MIN.FileTransfer.Services.Contracts.Interfaces;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Tests.Common;
using Moq;

namespace MIN.FileTransfer.Tests;

/// <summary>
/// DI-контейнер с настоящими обработчиками FileTransfer и тестовыми зависимостями
/// </summary>
public sealed class FileTransferHandlerTestFactory : IDisposable
{
    private readonly ServiceProvider provider;
    private readonly TestRoomFactory rooms = new();
    private readonly TestIdentityDataPathProvider paths = new();

    /// <summary>
    /// Хранилище комнат
    /// </summary>
    public IRoomStore RoomStore { get; }

    /// <summary>
    /// Мок сервиса координации передачи файлов
    /// </summary>
    public Mock<IFileTransferService> FileTransferService { get; } = new();

    /// <summary>
    /// Мок сервиса квот на файлы
    /// </summary>
    public Mock<IFileQuotaService> FileQuota { get; } = new();

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="FileTransferHandlerTestFactory"/>
    /// </summary>
    public FileTransferHandlerTestFactory()
    {
        RoomStore = new RoomStore(rooms.Factory);

        var services = new ServiceCollection();
        services.AddSingleton(RoomStore);
        services.AddSingleton(FileTransferService.Object);
        services.AddSingleton(FileQuota.Object);
        services.AddSingleton(new Mock<IFileStorageService>().Object);
        services.AddSingleton(new Mock<ILoggerProvider>().Object);
        services.AddSingleton(new Mock<IEventBus>().Object);
        services.AddSingleton(new Mock<IMessageSender>().Object);
        services.AddSingleton(new Mock<IMessageRouter>().Object);
        services.AddSingleton(new Mock<IRoomPersistenceService>().Object);
        services.RegisterMultipleInterfacesAssignableFromAnchor<IMessageHandler, IFileTransferHandlerAnchor>(ServiceLifetime.Singleton);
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
        paths.Dispose();
    }
}
