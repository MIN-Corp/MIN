using System;
using System.Threading;
using System.Threading.Tasks;
using MIN.Common.Core.Contracts.Interfaces;
using MIN.Desktop.Contracts.Interfaces;
using MIN.Desktop.ViewModels.Modals;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Helpers.Contracts.Models.Enums;
using MIN.Helpers.Updates.Contracts.Interfaces;

namespace MIN.Desktop.Infrastructure.Services;

/// <inheritdoc cref="IHostedService"/>
public class UpdateCheckService : IHostedService
{
    private const int StartDelaySeconds = 3;

    private readonly IUpdateService updateService;
    private readonly IDialogService dialogService;
    private readonly ILoggerProvider logger;

    int IHostedService.Priority => 90;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="UpdateCheckService"/>
    /// </summary>
    public UpdateCheckService(IUpdateService updateService, IDialogService dialogService, ILoggerProvider logger)
    {
        this.updateService = updateService;
        this.dialogService = dialogService;
        this.logger = logger;
    }

    Task IHostedService.StartAsync(CancellationToken cancellationToken) => CheckAsync(cancellationToken);

    Task IHostedService.StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task CheckAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(StartDelaySeconds), cancellationToken);
            var result = await updateService.CheckForUpdatesAsync(cancellationToken);
            if (!result.IsUpdateAvailable)
            {
                return;
            }

            logger.Log($"Показ окна обновления до версии {result.LatestVersion}", LogLevel.Information, typeof(UpdateCheckService));
            await dialogService.ShowAsync<UpdateModalViewModel>(vm => vm.Initialize(result));
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            logger.Log($"Ошибка проверки обновлений: {ex.Message}", LogLevel.Error, typeof(UpdateCheckService));
        }
    }
}
