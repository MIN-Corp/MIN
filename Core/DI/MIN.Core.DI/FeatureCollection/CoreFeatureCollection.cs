using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Interfaces.Lifecycle;
using MIN.Core.Services.Contracts.Interfaces.Persistence;
using MIN.Core.Services.Contracts.Interfaces.Roles;
using MIN.Core.Stores.Contracts.Interfaces;

namespace MIN.Core.DI.FeatureCollection;

/// <inheritdoc cref="ICoreFeatureCollection"/>
public class CoreFeatureCollection : ICoreFeatureCollection
{
    /// <inheritdoc cref="IRoomLifecycleManager"/>
    public IRoomLifecycleManager Lifecycle { get; }

    /// <inheritdoc cref="IRoomFactory"/>
    public IRoomFactory RoomFactory { get; }

    /// <inheritdoc cref="IRoomStore"/>
    public IRoomStore RoomStore { get; }

    /// <inheritdoc cref="IRoomRulesAcceptanceStore"/>
    public IRoomRulesAcceptanceStore RoomRulesAcceptanceStore { get; }

    /// <inheritdoc cref="IRoomPersistenceService"/>
    public IRoomPersistenceService RoomPersistence { get; }

    /// <inheritdoc cref="IEventBus"/>
    public IEventBus EventBus { get; }

    /// <inheritdoc cref="IIdentityService"/>
    public IIdentityService IdentityService { get; }

    /// <inheritdoc cref="IAdminCommandService"/>
    public IAdminCommandService AdminCommands { get; }

    /// <inheritdoc cref="IRoleService"/>
    public IRoleService Roles { get; }

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="CoreFeatureCollection"/>
    /// </summary>
    public CoreFeatureCollection(IRoomLifecycleManager lifecycle,
        IRoomFactory roomFactory,
        IRoomStore roomStore,
        IRoomRulesAcceptanceStore roomRulesAcceptanceStore,
        IRoomPersistenceService roomPersistence,
        IEventBus eventBus,
        IIdentityService identityService,
        IAdminCommandService adminCommands,
        IRoleService roles)
    {
        Lifecycle = lifecycle;
        RoomFactory = roomFactory;
        RoomStore = roomStore;
        RoomRulesAcceptanceStore = roomRulesAcceptanceStore;
        RoomPersistence = roomPersistence;
        EventBus = eventBus;
        IdentityService = identityService;
        AdminCommands = adminCommands;
        Roles = roles;
    }
}
