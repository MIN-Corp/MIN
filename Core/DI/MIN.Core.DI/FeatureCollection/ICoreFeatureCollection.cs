using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Interfaces.Helpers;
using MIN.Core.Services.Contracts.Interfaces.Lifecycle;
using MIN.Core.Services.Contracts.Interfaces.Persistence;
using MIN.Core.Services.Contracts.Interfaces.Roles;
using MIN.Core.Stores.Contracts.Interfaces;

namespace MIN.Core.DI.FeatureCollection;

/// <summary>
/// Набор функциональностей для Core
/// </summary>
public interface ICoreFeatureCollection
{
    /// <inheritdoc cref="IRoomLifecycleManager"/>
    IRoomLifecycleManager Lifecycle { get; }

    /// <inheritdoc cref="IRoomService"/>
    IRoomService Room { get; }

    /// <inheritdoc cref="IMessageService"/>
    IMessageService Messages { get; }

    /// <inheritdoc cref="IRoomFactory"/>
    IRoomFactory Factory { get; }

    /// <inheritdoc cref="IRoomStore"/>
    IRoomStore Store { get; }

    /// <inheritdoc cref="IRoomRulesAcceptanceStore"/>
    IRoomRulesAcceptanceStore RulesAcceptanceStore { get; }

    /// <inheritdoc cref="IRoomPersistenceService"/>
    IRoomPersistenceService Persistence { get; }

    /// <inheritdoc cref="IEventBus"/>
    IEventBus EventBus { get; }

    /// <inheritdoc cref="IIdentityService"/>
    IIdentityService Identity { get; }

    /// <inheritdoc cref="IAdminCommandService"/>
    IAdminCommandService Admin { get; }

    /// <inheritdoc cref="IRoleService"/>
    IRoleService Roles { get; }
}
