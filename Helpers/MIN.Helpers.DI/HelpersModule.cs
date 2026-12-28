using Microsoft.Extensions.DependencyInjection;
using MIN.Common.Mvc;
using MIN.Common.Mvc.Extensions;
using MIN.Helpers.DI.FeatureCollection;
using MIN.Helpers.Services;
using MIN.Helpers.Updates.DI;

namespace MIN.Helpers.DI;

/// <summary>
/// Модуль регистрации зависимостей для Helpers
/// </summary>
public class HelpersModule : Module
{
    /// <inheritdoc />
    protected override void Load(IServiceCollection services)
    {
        services.RegisterModule<UpdatesModule>();
        services.RegisterAsImplementedInterfaces<LoggerProvider>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<AppDataProvider>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<FileSystemSettingsStorage>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<SettingsProvider>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<HelperFeatureCollection>(ServiceLifetime.Singleton);
    }
}
