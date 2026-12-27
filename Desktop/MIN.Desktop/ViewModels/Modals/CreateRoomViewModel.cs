using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Stores.Contracts.Registries.Interfaces;
using MIN.Core.Transport.Contracts.Helpers;
using MIN.Core.Transport.Contracts.Models;
using MIN.Desktop.Contracts.Enums;
using MIN.Desktop.Contracts.Models;
using MIN.Desktop.Infrastructure.Services;
using MIN.Desktop.Infrastructure.Validators;
using MIN.Desktop.ViewModels.Base;
using MIN.Helpers.Services;

namespace MIN.Desktop.ViewModels.Modals;

/// <summary>
/// Модель окна создания комнаты
/// </summary>
public partial class CreateRoomViewModel : ModalViewModelBase
{
    /// <summary>
    /// Маска существующего пароля (настоящий пароль не хранится и не может быть показан)
    /// </summary>
    private const string ExistingPasswordMask = "••••••••";

    private int roomCurrentParticipantCount;

    [ObservableProperty]
    [Display(Name = "Имя комнаты")]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Придумайте имя для комнаты")]
    [FileName]
    [NotEndsWith(".")]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyDataErrorInfo]
    [RoomCapacity]
    public partial int RoomMaxPlayers { get; set; } = 8;

    [IntValue]
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Введите порт")]
    [Range(1024, ushort.MaxValue, ErrorMessage = "Порт должен быть от 1024 до 65535")]
    public partial int Port { get; set; } = 5550;

    /// <summary>
    /// Локальное обнаружение
    /// </summary>
    [ObservableProperty]
    public partial bool EnableLocalDiscovery { get; set; } = true;

    /// <summary>
    /// Проброска порта
    /// </summary>
    [ObservableProperty]
    public partial bool EnablePortForwarding { get; set; }

    /// <summary>
    /// Radmin
    /// </summary>
    [ObservableProperty]
    public partial bool EnableRadmin { get; set; }

    /// <summary>
    /// Публикация в web
    /// </summary>
    [ObservableProperty]
    public partial bool EnableWeb { get; set; }

    /// <summary>
    /// Создание или редактирование комнаты
    /// </summary>
    [ObservableProperty]
    public partial bool IsNew { get; set; } = true;

    /// <summary>
    /// Обнаружен Radmin
    /// </summary>
    [ObservableProperty]
    public partial bool RadminInstalled { get; set; }

    /// <summary>
    /// Обнаружен Hamachi
    /// </summary>
    [ObservableProperty]
    public partial bool HamachiInstalled { get; set; }

    /// <summary>
    /// Пароль комнаты
    /// </summary>
    [ObservableProperty]
    public partial string Password { get; set; } = "";

    /// <summary>
    /// У комнаты уже установлен пароль
    /// </summary>
    [ObservableProperty]
    public partial bool HasExistingPassword { get; set; }

    /// <summary>
    /// Решение по паролю, прочитанное вызывающим кодом после закрытия окна
    /// </summary>
    public RoomPasswordChange PasswordAction { get; private set; }

    /// <summary>
    /// Новый пароль (для <see cref="RoomPasswordChange.Set"/>)
    /// </summary>
    public string? NewPassword { get; private set; }

    /// <summary>
    /// Правила комнаты для новых участников (пусто — не заданы)
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyDataErrorInfo]
    [MaxLength(2000, ErrorMessage = "Правила комнаты должны быть до 2000 символов")]
    public partial string Rules { get; set; } = "";

    /// <summary>
    /// Название окна
    /// </summary>
    [ObservableProperty]
    public partial string Title { get; set; } = "MIN - Создание комнаты";

    /// <summary>
    /// Настраиваемая комната
    /// </summary>
    public RoomInfo Room { get; private set; } = new();

    /// <summary>
    /// Настройки глобальности сети
    /// </summary>
    public NetworkOptions NetworkOptions { get; private set; }

    /// <summary>
    /// Медленный режим: интервал между сообщениями, в секундах (0 — отключён)
    /// </summary>
    [IntValue]
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyDataErrorInfo]
    [Range(0, 3600, ErrorMessage = "Медленный режим должен быть от 0 до 3600 секунд")]
    public partial int SlowModeSeconds { get; set; }

    /// <summary>
    /// Максимальная длина сообщения в символах (0 — без ограничения)
    /// </summary>
    [IntValue]
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyDataErrorInfo]
    [Range(0, 100_000, ErrorMessage = "Длина сообщения должна быть от 0 до 100000 символов")]
    public partial int MaxMessageLength { get; set; } = 4000;

    /// <summary>
    /// Максимум сообщений в истории (0 — без ограничения)
    /// </summary>
    [IntValue]
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyDataErrorInfo]
    [Range(0, 1_000_000, ErrorMessage = "Лимит истории должен быть от 0 до 1000000")]
    public partial int MaxHistoryMessages { get; set; } = 2000;

    /// <summary>
    /// Максимальный размер файла в мегабайтах (0 — без ограничения)
    /// </summary>
    [IntValue]
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyDataErrorInfo]
    [Range(0, 4096, ErrorMessage = "Размер файла должен быть от 0 до 4096 МБ")]
    public partial int MaxFileSizeMb { get; set; } = 100;

    /// <summary>
    /// Максимум файлов в комнате (0 — без ограничения)
    /// </summary>
    [IntValue]
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyDataErrorInfo]
    [Range(0, 100_000, ErrorMessage = "Лимит файлов должен быть от 0 до 100000")]
    public partial int MaxFileCount { get; set; }

    /// <summary>
    /// Хранилище файлов в мегабайтах (0 — без ограничения)
    /// </summary>
    [IntValue]
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyDataErrorInfo]
    [Range(0, 1_048_576, ErrorMessage = "Хранилище должно быть от 0 до 1048576 МБ")]
    public partial int MaxTotalStorageMb { get; set; } = 1024;

    /// <summary>
    /// Максимум одновременных передач файлов (0 — без ограничения)
    /// </summary>
    [IntValue]
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyDataErrorInfo]
    [Range(0, 100, ErrorMessage = "Лимит передач должен быть от 0 до 100")]
    public partial int MaxActiveTransfers { get; set; } = 10;

    /// <summary>
    /// Максимум одновременных сессий (0 — без ограничения)
    /// </summary>
    [IntValue]
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyDataErrorInfo]
    [Range(0, 50, ErrorMessage = "Лимит сессий должен быть от 0 до 50")]
    public partial int MaxActiveSessions { get; set; }

    /// <summary>
    /// Максимум попыток подключения с одного IP в минуту (0 — без ограничения)
    /// </summary>
    [IntValue]
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyDataErrorInfo]
    [Range(0, 1000, ErrorMessage = "Лимит попыток должен быть от 0 до 1000")]
    public partial int MaxJoinsPerMinute { get; set; }

    /// <summary>
    /// Разрешены ли звонки
    /// </summary>
    [ObservableProperty]
    public partial bool CallsAllowed { get; set; } = true;

    /// <summary>
    /// Разрешена ли демонстрация экрана
    /// </summary>
    [ObservableProperty]
    public partial bool ScreenDemoAllowed { get; set; } = true;

    /// <summary>
    /// Выбранное качество демонстрации
    /// </summary>
    [ObservableProperty]
    public partial QualityOption? SelectedQuality { get; set; }

    /// <summary>
    /// Доступные варианты качества демонстрации
    /// </summary>
    public IReadOnlyList<QualityOption> QualityOptions { get; } =
    [
        new(RoomScreenDemoQuality.Low, "Низкое"),
        new(RoomScreenDemoQuality.Medium, "Среднее"),
        new(RoomScreenDemoQuality.High, "Высокое"),
    ];

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="CreateRoomViewModel"/>
    /// </summary>
    public CreateRoomViewModel(IRoomConnectionRegistry registry)
    {
        if (Design.IsDesignMode)
        {
            return;
        }

        var installedVpns = NetworkHelper.GetVpnIps().ToArray();

        if (installedVpns.Any(x => x.NetworkName.Contains("Radmin")))
        {
            RadminInstalled = true;
        }

        if (installedVpns.Any(x => x.NetworkName.Contains("Hamachi")))
        {
            HamachiInstalled = true;
        }

        Port += registry.GetServerConnectionCount();
    }

    /// <summary>
    /// Инициализировать с уже созданной комнатой
    /// </summary>
    public void InitializeWithRoom(RoomInfo room, NetworkOptions networkOptions)
    {
        Title = $"Редактирование комнаты {room.Name}";

        IsNew = false;
        Room = room;
        Name = room.Name;
        HasExistingPassword = room.HasPassword;

        if (HasExistingPassword)
        {
            Password = ExistingPasswordMask;
        }
        roomCurrentParticipantCount = room.ParticipantCount;

        RoomMaxPlayers = room.MaximumParticipants;
        NetworkOptions = networkOptions;

        EnableLocalDiscovery = NetworkOptions.EnableLocalDiscovery;
        EnablePortForwarding = NetworkOptions.EnablePortForwarding;
        EnableRadmin = NetworkOptions.EnableRadmin;
        EnableWeb = NetworkOptions.EnableWeb;
        Port = NetworkOptions.PrefferredPort;
        LoadLimits(room.Limits);
        Rules = room.Rules ?? "";
    }

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private void Create()
    {
        if (!IsNew && RoomMaxPlayers > 0 && roomCurrentParticipantCount > RoomMaxPlayers)
        {
            InAppNotifier.Error("Вы не можете поставить максимальное количество участников меньше, чем их текущее кол-во");
            return;
        }

        Room.Name = Name;

        Room.MaximumParticipants = RoomMaxPlayers;

        NetworkOptions = new NetworkOptions
        {
            PrefferredPort = (ushort)Port,
            EnableLocalDiscovery = EnableLocalDiscovery,
            EnablePortForwarding = EnablePortForwarding,
            EnableRadmin = EnableRadmin,
            EnableWeb = EnableWeb,
        };

        if (!IsNew && HasExistingPassword)
        {
            PasswordAction = Password == ExistingPasswordMask ? RoomPasswordChange.Keep
                : string.IsNullOrEmpty(Password) ? RoomPasswordChange.Clear
                : RoomPasswordChange.Set;
        }
        else
        {
            PasswordAction = string.IsNullOrEmpty(Password) ? RoomPasswordChange.Keep : RoomPasswordChange.Set;
        }

        NewPassword = PasswordAction == RoomPasswordChange.Set ? Password : null;
        Room.Limits = BuildLimits();
        Room.Rules = string.IsNullOrWhiteSpace(Rules) ? null : Rules.Trim();

        Close(ButtonOptions.Ok);
    }

    /// <summary>
    /// Заполнить поля лимитов из комнаты
    /// </summary>
    private void LoadLimits(RoomLimits? limits)
    {
        var effectiveLimits = limits ?? new RoomLimits();

        SlowModeSeconds = effectiveLimits.SlowModeSeconds;
        MaxMessageLength = effectiveLimits.MaxMessageLength;
        MaxHistoryMessages = effectiveLimits.MaxHistoryMessages;
        MaxFileSizeMb = (int)(effectiveLimits.MaxFileSizeBytes / (1024 * 1024));
        MaxFileCount = effectiveLimits.MaxFileCount;
        MaxTotalStorageMb = (int)(effectiveLimits.MaxTotalStorageBytes / (1024 * 1024));
        MaxActiveTransfers = effectiveLimits.MaxActiveTransfers;
        MaxActiveSessions = effectiveLimits.MaxActiveSessions;
        MaxJoinsPerMinute = effectiveLimits.MaxJoinsPerMinute;
        CallsAllowed = effectiveLimits.CallsAllowed;
        ScreenDemoAllowed = effectiveLimits.ScreenDemoAllowed;
        SelectedQuality = QualityOptions.FirstOrDefault(x => x.Quality == effectiveLimits.ScreenDemoQuality)
                          ?? QualityOptions[1];
    }

    /// <summary>
    /// Собрать лимиты комнаты из полей окна
    /// </summary>
    private RoomLimits BuildLimits() => new()
    {
        SlowModeSeconds = SlowModeSeconds,
        MaxMessageLength = MaxMessageLength,
        MaxHistoryMessages = MaxHistoryMessages,
        MaxFileSizeBytes = (long)MaxFileSizeMb * 1024 * 1024,
        MaxFileCount = MaxFileCount,
        MaxTotalStorageBytes = (long)MaxTotalStorageMb * 1024 * 1024,
        MaxActiveTransfers = MaxActiveTransfers,
        MaxActiveSessions = MaxActiveSessions,
        MaxJoinsPerMinute = MaxJoinsPerMinute,
        CallsAllowed = CallsAllowed,
        ScreenDemoAllowed = ScreenDemoAllowed,
        ScreenDemoQuality = SelectedQuality?.Quality ?? RoomScreenDemoQuality.Medium,
    };

    private bool CanCreate() => !HasErrors;
}
