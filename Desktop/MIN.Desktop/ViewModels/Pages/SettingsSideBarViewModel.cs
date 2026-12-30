using System;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MIN.Common.Core.Extensions;
using MIN.Desktop.Contracts.Constants;
using MIN.Desktop.Contracts.Enums;
using MIN.Desktop.Contracts.Interfaces;
using MIN.Desktop.Infrastructure.Validators;
using MIN.Desktop.ViewModels.Base;
using MIN.Desktop.ViewModels.Modals;
using MIN.DI.FeatureCollection;
using MIN.Helpers.Contracts.Models;
using MIN.Helpers.Contracts.Models.Enums;
using MIN.Helpers.Updates.Contracts.Constants;

namespace MIN.Desktop.ViewModels.Pages;

/// <summary>
/// Модель боковой панели настроек
/// </summary>
public partial class SettingsSideBarViewModel : ValidatingRoutableViewModelBase
{
    private const string IssueHandlingLink = @"https://github.com/MIN-Corp/MIN/issues/new";

    private readonly IMinFeatureCollection featureCollection;
    private readonly IDialogService dialogService;

    /// <inheritdoc />
    public override ViewLayoutType LayoutType => ViewLayoutType.LeftSideBar;

    /// <inheritdoc />
    public override EventHandler? OnNavigatedTo { get; }

    /// <summary>
    /// Текущие настройки
    /// </summary>
    [ObservableProperty]
    public partial Settings Settings { get; set; } = null!;

    /// <summary>
    /// Микрофоны
    /// </summary>
    public AvaloniaList<string> InputDevices { get; set; } = [];

    /// <summary>
    /// Динамики
    /// </summary>
    public AvaloniaList<string> OutputDevices { get; set; } = [];

    /// <summary>
    /// Доступные шумоподавления
    /// </summary>
    public AvaloniaList<string> NoiseReductions { get; set; } = [];

    /// <summary>
    /// Версия приложения
    /// </summary>
    [ObservableProperty]
    public partial string Version { get; set; } = string.Empty;

    /// <summary>
    /// Имя своего участника
    /// </summary>
    [ObservableProperty]
    [Display(Name = "Имя участника")]
    [NotifyDataErrorInfo]
    [ParticipantName]
    [Required(ErrorMessage = "Введите имя участника")]
    [NotEndsWith(".")]
    public partial string ParticipantName { get; set; } = string.Empty;

    /// <summary>
    /// Время ожидания поиска комнаты
    /// </summary>
    [ObservableProperty]
    [IntValue]
    [Range(100, DesktopConstants.RoomConnectionTimeoutMs, ErrorMessage = "Время ожидания поиска комнаты должно быть от 100 до 10000 миллисекунд")]
    [NotifyDataErrorInfo]
    public partial int DiscoveryTimeout { get; set; }

    /// <summary>
    /// Порт для обнаружения в сети
    /// </summary>
    [ObservableProperty]
    [IntValue]
    [Range(1, ushort.MaxValue, ErrorMessage = "Порт должен быть от 1 до 65535")]
    [NotifyDataErrorInfo]
    public partial int DiscoveryPort { get; set; }

    /// <summary>
    /// Включена ли светлая тема
    /// </summary>
    [ObservableProperty]
    public partial bool LightThemeEnabled { get; set; }

    /// <summary>
    /// Выбранное (по номеру) шумоподавление
    /// </summary>
    [ObservableProperty]
    public partial int ChosenNoiseReduction { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="SettingsSideBarViewModel"/>
    /// </summary>
    public SettingsSideBarViewModel(IMinFeatureCollection featureCollection,
        IDialogService dialogService)
    {
        this.featureCollection = featureCollection;
        this.dialogService = dialogService;

        if (Design.IsDesignMode)
        {
            return;
        }

        var inputDeviceNames = featureCollection.Audio.AudioDeviceService.GetInputDevices(asDecoded: true).Select(x => x.Name);
        foreach (var name in inputDeviceNames)
        {
            InputDevices.Add(name);
        }

        var outputDeviceNames = featureCollection.Audio.AudioDeviceService.GetOutputDevices(asDecoded: true).Select(x => x.Name);
        foreach (var name in outputDeviceNames)
        {
            OutputDevices.Add(name);
        }

        foreach (NoiseReduction denoiser in Enum.GetValues(typeof(NoiseReduction)))
        {
            NoiseReductions.Add(denoiser.GetDescription());
        }

        featureCollection.Helper.SettingsProvider.OnSettingsSaved += FillControls;

        OnNavigatedTo = ActionOnNavigatedTo;

        FillControls();

        Application.Current!.RequestedThemeVariant = Settings.LightThemeEnabled
            ? ThemeVariant.Light
            : ThemeVariant.Dark;
    }

    private void ActionOnNavigatedTo(object? sender, EventArgs e)
        => ParticipantName = featureCollection.Core.IdentityService.SelfParticipant.Name;

    partial void OnLightThemeEnabledChanged(bool value)
        => Dispatcher.UIThread.Invoke(() => Application.Current!.RequestedThemeVariant = value ? ThemeVariant.Light : ThemeVariant.Dark);

    /// <summary>
    /// Вернуться назад
    /// </summary>
    [RelayCommand]
    private async Task Back()
    {
        if (CanSave())
        {
            Settings.DiscoveryPort = DiscoveryPort;
            Settings.DiscoveryTimeout = DiscoveryTimeout;
            var localParticipant = featureCollection.Core.IdentityService.SelfParticipant;
            localParticipant.Name = ParticipantName;
        }

        Settings.LightThemeEnabled = LightThemeEnabled;

        if (ChosenNoiseReduction >= 0 && ChosenNoiseReduction < Enum.GetValues(typeof(NoiseReduction)).Length)
        {
            Settings.NoiseReduction = (NoiseReduction)ChosenNoiseReduction;
        }

        await featureCollection.Helper.SettingsProvider.SaveSettings(Settings);
        ChangeViewToPrevious();

        if (CanSave())
        {
            await featureCollection.Core.IdentityService.SaveParticipant(featureCollection.Core.IdentityService.SelfParticipant);
        }
    }

    /// <summary>
    /// Открыть окно логов
    /// </summary>
    public async Task OpenLogsAsync()
    {
        await dialogService.ShowAsync<LogViewModel>();
        ChangeViewToPrevious();
    }

    /// <summary>
    /// Показать условия использования
    /// </summary>
    [RelayCommand]
    private async Task ShowTerms()
        => await dialogService.ShowDialogAsync<TermsViewModel>(vm => vm.IsReviewMode = true);

    /// <summary>
    /// Сообщить об ошибке
    /// </summary>
    [RelayCommand]
    private static void AnnounceErrorAtIssues()
        => Process.Start(new ProcessStartInfo
        {
            FileName = IssueHandlingLink,
            UseShellExecute = true
        });

    /// <summary>
    /// Проверить наличие обновлений
    /// </summary>
    [RelayCommand]
    private async Task CheckForUpdates()
    {
        var result = await featureCollection.Helper.UpdateService.CheckForUpdatesAsync(CancellationToken.None);

        if (result.IsUpdateAvailable)
        {
            await dialogService.ShowSingleAsync<UpdateModalViewModel>(vm => vm.Initialize(result));
            return;
        }

        if (!result.IsSupported)
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = UpdatesConstants.ReleasesPageUrl,
                UseShellExecute = true
            });
            return;
        }

        if (result.Error is not null)
        {
            await dialogService.ShowDialogAsync<DialogBoxViewModel>(vm =>
            {
                vm.Title = "Обновления";
                vm.Description = $"Не удалось проверить обновления: {result.Error}";
                vm.ButtonOptions = ButtonOptions.Ok;
            });
            return;
        }

        await dialogService.ShowDialogAsync<DialogBoxViewModel>(vm =>
        {
            vm.Title = "Обновления";
            vm.Description = "У вас установлена последняя версия приложения";
            vm.ButtonOptions = ButtonOptions.Ok;
        });
    }

    private void FillControls()
    {
        Version = $"Версия: {featureCollection.Helper.VersionProvider.Version}";

        Settings = featureCollection.Helper.SettingsProvider.GetSettings();
        LightThemeEnabled = Settings.LightThemeEnabled;
        DiscoveryTimeout = Settings.DiscoveryTimeout;
        DiscoveryPort = Settings.DiscoveryPort;
        ChosenNoiseReduction = (int)Settings.NoiseReduction;

        ParticipantName = featureCollection.Core.IdentityService.SelfParticipant.Name;
    }

    private bool CanSave() => !HasErrors;
}
