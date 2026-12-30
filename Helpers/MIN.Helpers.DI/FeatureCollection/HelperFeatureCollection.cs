using MIN.Helpers.Contracts.Interfaces;
using MIN.Helpers.Contracts.Interfaces.SettingsServices;
using MIN.Helpers.Updates.Contracts.Interfaces;

namespace MIN.Helpers.DI.FeatureCollection;

/// <inheritdoc cref="IHelperFeatureCollection"/>
public class HelperFeatureCollection : IHelperFeatureCollection
{
    /// <inheritdoc cref="IUpdateService"/>
    public IUpdateService UpdateService { get; }

    /// <inheritdoc cref="ISettingsProvider"/>
    public ISettingsProvider SettingsProvider { get; }

    /// <inheritdoc cref="IAppDataProvider"/>
    public IAppDataProvider AppDataProvider { get; }

    /// <inheritdoc cref="INotificationService"/>
    public INotificationService NotificationService { get; }

    /// <inheritdoc cref="ILoggerProvider"/>
    public ILoggerProvider Logger { get; }

    /// <inheritdoc cref="IVersionProvider"/>
    public IVersionProvider VersionProvider { get; }

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="HelperFeatureCollection"/>
    /// </summary>
    public HelperFeatureCollection(IUpdateService updateService,
        ISettingsProvider settingsProvider,
        IAppDataProvider appDataProvider,
        INotificationService notificationService,
        ILoggerProvider logger,
        IVersionProvider versionProvider)
    {
        UpdateService = updateService;
        SettingsProvider = settingsProvider;
        AppDataProvider = appDataProvider;
        NotificationService = notificationService;
        Logger = logger;
        VersionProvider = versionProvider;
    }
}
