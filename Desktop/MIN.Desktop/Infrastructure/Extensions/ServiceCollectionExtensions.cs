using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MIN.Common.Core.Contracts.Interfaces;
using MIN.Common.Mvc.Extensions;
using MIN.Desktop.Contracts.Attributes;
using MIN.Desktop.Contracts.Interfaces;
using MIN.Desktop.Contracts.Models;
using MIN.Desktop.Infrastructure.Services;
using MIN.Desktop.ViewModels.Base.Interfaces;
using MIN.Desktop.ViewModels.Pages;
using MIN.Desktop.ViewModels.Pages.ChatViewModels;
using MIN.Desktop.ViewModels.Windows;
using MIN.Desktop.Views;
using MIN.Desktop.Views.Base;
using MIN.DI;
#if MIN_WINDOWS
using MIN.ScreenDemo.Capture.Windows;
#else
using MIN.ScreenDemo.DI;
#endif
using ServiceScan.SourceGenerator;

namespace MIN.Desktop.Infrastructure.Extensions;

/// <summary>
/// Расширения для <see cref="IServiceCollection"/> для приложения
/// </summary>
public static partial class ServiceCollectionExtensions
{
    /// <summary>
    /// Добавить все сервисы для приложения
    /// </summary>
    public static IServiceCollection AddAppServices(this IServiceCollection services)
        => services
            // UI
            .AddServices()
            .AddSingleton<TrayService>()
            .AddSingleton<Window, MainWindow>()
            .AddSingleton<MainWindowViewModel>()
            .AddSingleton<Func<IMultiRoutingWindow>>(provider => provider.GetRequiredService<MainWindowViewModel>)
            .AddSingleton<Func<Window>>(provider => () =>
            {
                var hostedServices = provider.GetServices<IHostedService>().OrderBy(x => x.Priority);
                var cts = provider.GetRequiredService<ICtsProvider>().AppCts;

                var window = provider.GetRequiredService<Window>();
                window.DataContext = provider.GetRequiredService<MainWindowViewModel>();
                var servicesStopped = false;

                var trayService = provider.GetRequiredService<TrayService>();
                trayService.ExitRequested += () =>
                {
                    if (window is MainWindow mainWindow)
                    {
                        mainWindow.MinimizeToTrayEnabled = false;
                        window.Close();
                    }
                };

                window.Closing += OnClose;
                window.Closed += (_, _) => trayService.Dispose();

                return window;

                async void OnClose(object? sender, WindowClosingEventArgs e)
                {
                    if (servicesStopped)
                    {
                        return;
                    }

                    e.Cancel = true;
                    servicesStopped = true;

                    foreach (var svc in hostedServices)
                    {
                        try
                        {
                            using var stopCts = CancellationTokenSource.CreateLinkedTokenSource(cts.Token);
                            stopCts.CancelAfter(TimeSpan.FromSeconds(15));
                            await svc.StopAsync(stopCts.Token);
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine($"{svc.GetType().Name} failed at stopping : {ex.Message}");
                        }
                    }

                    window.Close();
                }
            })
            .AddDialogs()
            .AddViews()
            .AddCards()
            .AddViewModels()
            .AddTransient<ChatViewModel>() // перезаписывает Singleton на Transient
            .AddTransient<ChatSideBarViewModel>(); // перезаписывает Singleton на Transient

    private static IServiceCollection AddServices(this IServiceCollection services)
    {
        services.RegisterMultipleInterfacesAssignableTo<IHostedService, UpdateCheckService>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<CtsProvider>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<NotificationService>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<DialogService>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<ChatViewModelFactory>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<RoomConnectionUiService>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<ChatViewsRegistry>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<ScreenDemoWindowsService>(ServiceLifetime.Singleton);
        services.RegisterAsImplementedInterfaces<TermsAcceptanceService>(ServiceLifetime.Singleton);
        #if MIN_WINDOWS
        services.RegisterModule<ScreenDemoCaptureWindowsModule>();
        #else
        services.RegisterModule<ScreenDemoCaptureUnsupportedModule>();
        #endif
        services.RegisterModule<MinModule>();
        return services;
    }

    [ScanForTypes(AttributeFilter = typeof(ModalForViewModelAttribute), Handler = nameof(AddDialog))]
    private static partial IServiceCollection AddDialogs(this IServiceCollection services);

    [GenerateServiceRegistrations(AssignableTo = typeof(RoutableViewBase<>), ExcludeAssignableTo = typeof(MainWindow), AsSelf = true)]
    private static partial IServiceCollection AddViews(this IServiceCollection services);

    [GenerateServiceRegistrations(AssignableTo = typeof(CardViewBase<>), AsSelf = true)]
    private static partial IServiceCollection AddCards(this IServiceCollection services);

    [GenerateServiceRegistrations(AssignableTo = typeof(IViewModel), ExcludeAssignableTo = typeof(MainWindowViewModel), AsSelf = true, Lifetime = ServiceLifetime.Singleton)]
    private static partial IServiceCollection AddViewModels(this IServiceCollection services);

    private static void AddDialog<TDialog>(this IServiceCollection services) where TDialog : ModalViewBase
    {
        services.AddTransient<TDialog>();
        services.TryAddTransient(GetViewModelType());
        services.AddSingleton(provider => new ModalMapping(GetViewModelType(), viewModel =>
        {
            TDialog dialog = provider.GetRequiredService<TDialog>();
            dialog.DataContext = provider.GetRequiredService(viewModel);
            return dialog;
        }));
        return;

        static Type GetViewModelType() => typeof(TDialog).GetCustomAttribute<ModalForViewModelAttribute>()?.ViewModelType
            ?? throw new Exception($"No ViewModel assigned to {typeof(TDialog).Name}");
    }
}
