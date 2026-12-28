using Microsoft.Extensions.DependencyInjection;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Common.Mvc.Extensions;
using MIN.DI;
using MIN.ScreenDemo.DI;

namespace MIN.Cli.Infrastructure.Extensions;

/// <summary>
/// Регистрация сервисов консольного хоста
/// </summary>
public static class CliServiceCollectionExtensions
{
    /// <summary>
    /// Добавить все сервисы CLI
    /// </summary>
    public static IServiceCollection AddCliServices(this IServiceCollection services)
    {
        services.RegisterModule<MinModule>();
        services.RegisterModule<ScreenDemoCaptureUnsupportedModule>();
        services.RegisterAsImplementedInterfaces<ReplLoop>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<CommandRouter>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<ConsoleEventPrinter>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<ConsoleOutput>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<CliLifetime>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<FileInputHistory>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<RoomSelection>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<RoomJoinService>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<CliTermsGate>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<StartupCommandRunner>(ServiceLifetime.Singleton);
        services.RegisterMultipleInterfacesAssignableFromAnchor<ICliCommand, ICliCommandsAnchor>(ServiceLifetime.Singleton);
        services.AddSingleton<Func<IEnumerable<ICliCommand>>>(sp => sp.GetServices<ICliCommand>);
        return services;
    }
}
