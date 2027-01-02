using Microsoft.Extensions.DependencyInjection;
using MIN.Common.Mvc;
using MIN.Common.Mvc.Extensions;
using MIN.ScreenDemo.Services.Unsupported;

namespace MIN.ScreenDemo.DI;

/// <summary>
/// Модуль регистрации зависимостей для ScreenDemo
/// </summary>
public class ScreenDemoCaptureUnsupportedModule  : Module
{
    /// <inheritdoc />
    protected override void Load(IServiceCollection services)
    {
        services.RegisterAsImplementedInterfaces<UnsupportedScreenCaptureService>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<UnsupportedScreenSourceService>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<UnsupportedSystemAudioCaptureService>(ServiceLifetime.Singleton);
    }
}
