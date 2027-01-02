using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Interfaces.Helpers;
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

    /// <inheritdoc cref="IRoomService"/>
    public IRoomService Room { get; }

    /// <inheritdoc cref="IMessageService"/>
    public IMessageService Messages { get; }

    /// <inheritdoc cref="IRoomFactory"/>
    public IRoomFactory Factory { get; }

    /// <inheritdoc cref="IRoomStore"/>
    public IRoomStore Store { get; }

    /// <inheritdoc cref="IRoomRulesAcceptanceStore"/>
    public IRoomRulesAcceptanceStore RulesAcceptanceStore { get; }

    /// <inheritdoc cref="IRoomPersistenceService"/>
    public IRoomPersistenceService Persistence { get; }

    /// <inheritdoc cref="IEventBus"/>
    public IEventBus EventBus { get; }

    /// <inheritdoc cref="IIdentityService"/>
    public IIdentityService Identity { get; }

    /// <inheritdoc cref="IAdminCommandService"/>
    public IAdminCommandService Admin { get; }

    /// <inheritdoc cref="IRoleService"/>
    public IRoleService Roles { get; }

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="CoreFeatureCollection"/>
    /// </summary>
    public CoreFeatureCollection(IRoomLifecycleManager lifecycle,
        IRoomService room,
        IMessageService messages,
        IRoomFactory factory,
        IRoomStore store,
        IRoomRulesAcceptanceStore rulesAcceptanceStore,
        IRoomPersistenceService persistence,
        IEventBus eventBus,
        IIdentityService identity,
        IAdminCommandService admin,
        IRoleService roles)
    {
        Lifecycle = lifecycle;
        Room = room;
        Messages = messages;
        Factory = factory;
        Store = store;
        RulesAcceptanceStore = rulesAcceptanceStore;
        Persistence = persistence;
        EventBus = eventBus;
        Identity = identity;
        Admin = admin;
        Roles = roles;
    }
}
