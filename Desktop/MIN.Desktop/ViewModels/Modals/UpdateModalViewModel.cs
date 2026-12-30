using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MIN.Desktop.Infrastructure.Services;
using MIN.Desktop.ViewModels.Base;
using MIN.Helpers.Updates.Contracts.Interfaces;
using MIN.Helpers.Updates.Contracts.Models;

namespace MIN.Desktop.ViewModels.Modals;

/// <summary>
/// Модель окна обновления
/// </summary>
public partial class UpdateModalViewModel : ModalViewModelBase
{
    private readonly IUpdateService updateService;
    private UpdateCheckResult update = new();

    [ObservableProperty]
    public partial string WindowTitle { get; set; } = "Обновление";

    [ObservableProperty]
    public partial string Title { get; set; } = "";

    [ObservableProperty]
    public partial string Description { get; set; } = "";

    [ObservableProperty]
    public partial bool IsDownloading { get; set; }

    [ObservableProperty]
    public partial int Progress { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="UpdateModalViewModel"/>
    /// </summary>
    public UpdateModalViewModel(IUpdateService updateService)
    {
        this.updateService = updateService;
    }

    /// <summary>
    /// Заполнить модель данными обновления
    /// </summary>
    public void Initialize(UpdateCheckResult result)
    {
        update = result;
        Title = $"Доступна версия {result.LatestVersion}";
        Description = result.ReleaseNotes ?? string.Empty;
    }

    /// <summary>
    /// Уведомить модель о закрытии окна
    /// </summary>
    public void NotifyWindowClosed()
    {
        if (IsDownloading)
        {
            InAppNotifier.Info("Загрузка обновления продолжится в фоне. После завершения приложение перезапустится автоматически.");
        }
    }

    /// <summary>
    /// Скачать и применить обновление
    /// </summary>
    [RelayCommand]
    private async Task Update()
    {
        IsDownloading = true;
        Progress = 0;
        try
        {
            await updateService.DownloadUpdatesAsync(update, OnProgress, CancellationToken.None);
            updateService.ApplyUpdatesAndRestart(update);
        }
        catch (Exception ex)
        {
            InAppNotifier.Error($"Не удалось обновить приложение: {ex.Message}");
        }
        finally
        {
            IsDownloading = false;
        }
    }

    private void OnProgress(int percent) => Dispatcher.UIThread.Post(() => Progress = percent);
}
