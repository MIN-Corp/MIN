using MIN.Helpers.Contracts.Interfaces;
using MIN.Helpers.Contracts.Interfaces.SettingsServices;
using MIN.Helpers.Updates.Contracts.Interfaces;

namespace MIN.Helpers.DI.FeatureCollection;

/// <summary>
/// Набор функциональностей для Helper
/// </summary>
public interface IHelperFeatureCollection
{
    /// <inheritdoc cref="IUpdateService"/>
    IUpdateService UpdateService { get; }

    /// <inheritdoc cref="ISettingsProvider"/>
    ISettingsProvider SettingsProvider { get; }

    /// <inheritdoc cref="IAppDataProvider"/>
    IAppDataProvider AppDataProvider { get; }

    /// <inheritdoc cref="INotificationService"/>
    INotificationService NotificationService { get; }

    /// <inheritdoc cref="ILoggerProvider"/>
    ILoggerProvider Logger { get; }

    /// <inheritdoc cref="IVersionProvider"/>
    IVersionProvider VersionProvider { get; }
}
