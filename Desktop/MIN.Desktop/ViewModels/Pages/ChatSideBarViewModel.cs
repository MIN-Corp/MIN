using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Events;
using MIN.Core.Transport.Contracts.Extensions;
using MIN.Core.Transport.Contracts.Interfaces;
using MIN.Desktop.Contracts.Enums;
using MIN.Desktop.Contracts.Interfaces;
using MIN.Desktop.Infrastructure.Extensions;
using MIN.Desktop.Infrastructure.Services;
using MIN.Desktop.ViewModels.Base;
using MIN.Desktop.ViewModels.Cards;
using MIN.Desktop.ViewModels.Modals;
using MIN.Desktop.ViewModels.Pages.ChatViewModels;
using MIN.Desktop.ViewModels.Windows;
using MIN.DI.FeatureCollection;

namespace MIN.Desktop.ViewModels.Pages;

/// <summary>
/// Модель боковой панели чата
/// </summary>
public partial class ChatSideBarViewModel : RoutableViewModelBase
{
    private readonly IMinFeatureCollection featureCollection;
    private readonly IDialogService dialogService;
    private readonly CancellationTokenSource appCts = null!;
    private IClipboard? clipboard;

    private ParticipantInfo localParticipant = null!;
    private Guid roomId;
    private IEventScope? roomScope;

    /// <inheritdoc />
    public override ViewLayoutType LayoutType => ViewLayoutType.RightSideBar;

    /// <inheritdoc />
    public override bool RelatedToCentral => true;

    /// <inheritdoc />
    public override EventHandler? OnNavigatedTo { get; }

    /// <inheritdoc />
    public override EventHandler? OnNavigatedFrom { get; }

    /// <summary>
    /// Участники комнаты
    /// </summary>
    [ObservableProperty]
    public partial AvaloniaList<ParticipantCardViewModel> RoomParticipants { get; set; } = [];

    /// <summary>
    /// Комната
    /// </summary>
    [ObservableProperty]
    public partial Room Room { get; set; } = null!;

    /// <summary>
    /// Имя хоста
    /// </summary>
    [ObservableProperty]
    public partial string HostName { get; set; } = string.Empty;

    /// <summary>
    /// Адреса соединения
    /// </summary>
    [ObservableProperty]
    public partial AvaloniaList<ConnectionAddressViewModel> ConnectionAddresses { get; set; } = [];

    /// <summary>
    /// Адрес, выбранный для подключения. Null — подключаться автоматически
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReconnectButtonText))]
    public partial ConnectionAddressViewModel? ChosenConnectAddress { get; set; }

    /// <summary>
    /// Текст кнопки подключения
    /// </summary>
    public string ReconnectButtonText => ChosenConnectAddress is null
        ? "Подключиться"
        : $"Подключиться · {ChosenConnectAddress.Address}";

    /// <summary>
    /// Кол-во участников в сети
    /// </summary>
    [ObservableProperty]
    public partial int OnlineParticipantsCount { get; set; }

    /// <summary>
    /// Всего участников в комнате
    /// </summary>
    [ObservableProperty]
    public partial int TotalParticipantsCount { get; set; }

    /// <summary>
    /// Максимальное кол-во участников (0 — без лимита)
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowMaxParticipantsCount))]
    public partial int MaxParticipantsCount { get; set; }

    /// <summary>
    /// Показывать ли сегмент лимита участников (при 0 лимита нет)
    /// </summary>
    public bool ShowMaxParticipantsCount => MaxParticipantsCount > 0;

    /// <summary>
    /// Строка медленного режима
    /// </summary>
    [ObservableProperty]
    public partial string SlowModeInfo { get; set; } = string.Empty;

    /// <summary>
    /// Строка лимита длины сообщений
    /// </summary>
    [ObservableProperty]
    public partial string MessageLengthInfo { get; set; } = string.Empty;

    /// <summary>
    /// Строка лимита истории
    /// </summary>
    [ObservableProperty]
    public partial string HistoryInfo { get; set; } = string.Empty;

    /// <summary>
    /// Строка лимитов файлов
    /// </summary>
    [ObservableProperty]
    public partial string FilesInfo { get; set; } = string.Empty;

    /// <summary>
    /// Строка лимита сессий
    /// </summary>
    [ObservableProperty]
    public partial string SessionsInfo { get; set; } = string.Empty;

    /// <summary>
    /// Строка разрешённых функций
    /// </summary>
    [ObservableProperty]
    public partial string FeaturesInfo { get; set; } = string.Empty;

    /// <summary>
    /// Правила комнаты (null — не заданы)
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRules))]
    public partial string? RulesText { get; private set; }

    /// <summary>
    /// Заданы ли правила комнаты
    /// </summary>
    public bool HasRules => !string.IsNullOrWhiteSpace(RulesText);

    /// <summary>
    /// Пинг
    /// </summary>
    [ObservableProperty]
    public partial int Ping { get; set; }

    /// <summary>
    /// Является локальный пользователь хостом
    /// </summary>
    [ObservableProperty]
    public partial bool IsHost { get; set; }

    /// <summary>
    /// Находиться ли сейчас комната онлайн
    /// </summary>
    [ObservableProperty]
    public partial bool IsOnline { get; set; } = true;

    /// <summary>
    /// Включены ли уведомления
    /// </summary>
    [ObservableProperty]
    public partial bool NotificationsEnabled { get; set; }

    /// <summary>
    /// Открыта ли панель
    /// </summary>
    public bool IsOpened { get; private set; }

    /// <summary>
    /// Id выбранного участника для приватного общения
    /// </summary>
    public Guid? PrivateChatParticipantId { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ChatSideBarViewModel"/>
    /// </summary>
    public ChatSideBarViewModel(IMinFeatureCollection featureCollection,
        IDialogService dialogService,
        ICtsProvider ctsProvider)
    {
        this.featureCollection = featureCollection;
        this.dialogService = dialogService;

        if (Design.IsDesignMode)
        {
            return;
        }

        appCts = ctsProvider.AppCts;

        OnNavigatedTo = (_, _) => IsOpened = true;
        OnNavigatedFrom = (sender, _) =>
        {
            if ((sender is ChatViewModel chatVm && chatVm.RoomId == roomId)
                || (sender is ChatSideBarViewModel chatSideBarVm && chatSideBarVm.roomId == roomId))
            {
                IsOpened = false;
            }
        };
    }

    partial void OnNotificationsEnabledChanged(bool value)
        => Room.LocalRoomSettings.NotificationsEnabled = value;

    partial void OnIsOnlineChanged(bool value)
    {
        if (value)
        {
            return;
        }

        foreach (var participant in RoomParticipants)
        {
            participant.MarkAsOffline();
        }
    }

    /// <summary>
    /// Подгрузить данные о комнате и перезагрузить страницу
    /// </summary>
    public void LoadRoomDataAndRefresh(Room room, ParticipantInfo localParticipant)
    {
        this.localParticipant = localParticipant;
        Room = room;
        roomId = room.Id;
        roomScope?.Dispose();
        roomScope = featureCollection.Core.EventBus.CreateScope(roomId);
        roomScope.Subscribe<ParticipantUpdatedEvent>(OnSelfParticipantUpdated);
        roomScope.Subscribe<ParticipantRoleChangedEvent>(OnParticipantRoleChanged);
        NotificationsEnabled = room.LocalRoomSettings.NotificationsEnabled;

        UpdateStats(room);
        UpdateParticipantFlow(room.CurrentParticipants);
    }

    /// <summary>
    /// Обновить статы
    /// </summary>
    public void UpdateStats(Room room)
    {
        IsHost = room.HostParticipant.Id == localParticipant.Id;
        HostName = IsHost ? "Ты" : room.HostParticipant.Name;

        clipboard ??= MainWindowViewModel.GetWindow()?.Clipboard;

        RenderConnectionAddresses();

        UpdateParticipantsInfo();
        RulesText = room.Rules;

        UpdateLimitsInfo(room.Limits);
    }

    /// <summary>
    /// Обновить счётчики участников: онлайн / всего / максимум
    /// </summary>
    public void UpdateParticipantsInfo()
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(UpdateParticipantsInfo);
            return;
        }

        OnlineParticipantsCount = Room.OnlineParticipantsCount;
        TotalParticipantsCount = Room.ParticipantCount;
        MaxParticipantsCount = Room.MaximumParticipants;
    }

    private Task OnSelfParticipantUpdated(ParticipantUpdatedEvent eventMessage, CancellationToken cancellationToken)
    {
        if (eventMessage.NewParticipant.Id != localParticipant.Id)
        {
            return Task.CompletedTask;
        }

        UpdateSelfAdmin(eventMessage.NewParticipant.Role == ParticipantRole.Admin);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Обновить доступность меню команд хоста на карточке хоста
    /// </summary>
    private void UpdateSelfAdmin(bool selfIsAdmin)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => UpdateSelfAdmin(selfIsAdmin));
            return;
        }

        foreach (var card in RoomParticipants.Where(c => c.IsHost))
        {
            card.SetSelfIsAdmin(selfIsAdmin);
        }
    }

    private Task OnParticipantRoleChanged(ParticipantRoleChangedEvent eventMessage, CancellationToken cancellationToken)
    {
        UpdateCardAdminRole(eventMessage.ParticipantId, eventMessage.NewRole);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Обновить бейдж администратора на карточке участника (хост изменил роль)
    /// </summary>
    private void UpdateCardAdminRole(Guid participantId, ParticipantRole role)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => UpdateCardAdminRole(participantId, role));
            return;
        }

        RoomParticipants.FirstOrDefault(c => c.ParticipantId == participantId)?.SetAdminRole(role);
    }

    #region ConnectionAddresses

    /// <summary>
    /// Добавить адрес подключения
    /// </summary>
    [RelayCommand]
    private void AddAddress()
    {
        ConnectionAddresses.Add(new ConnectionAddressViewModel(null, clipboard, this, isNew: true)
        {
            IsEditing = true,
        });
    }

    partial void OnChosenConnectAddressChanged(ConnectionAddressViewModel? oldValue, ConnectionAddressViewModel? newValue)
    {
        if (oldValue != null)
        {
            oldValue.IsChosen = false;
        }

        if (newValue != null)
        {
            newValue.IsChosen = true;
        }
    }

    /// <summary>
    /// Выбрать адрес для подключения (null — автоматически)
    /// </summary>
    [RelayCommand]
    public void ChooseConnectAddress(ConnectionAddressViewModel? addressViewModel)
        => ChosenConnectAddress = addressViewModel;

    /// <summary>
    /// Удалить адрес подключения
    /// </summary>
    public void RemoveAddress(ConnectionAddressViewModel addressViewModel)
    {
        if (addressViewModel.Endpoint is null)
        {
            return;
        }

        Room.ConnectionAddresses = Room.ConnectionAddresses
            .Where(x => !x.SameTarget(addressViewModel.Endpoint))
            .ToList();

        // у хоста удаляем и из кастомных, иначе rehost вернёт адрес обратно
        if (IsHost)
        {
            Room.LocalRoomSettings.CustomEndpoints = Room.LocalRoomSettings.CustomEndpoints
                .Where(x => !x.SameTarget(addressViewModel.Endpoint))
                .ToList();
        }

        RenderConnectionAddresses();
    }

    /// <summary>
    /// Сохранить адрес после редактирования строки
    /// </summary>
    public void SaveAddress(ConnectionAddressViewModel addressViewModel, IEndpoint newEndpoint)
    {
        var addresses = Room.ConnectionAddresses.ToList();
        var index = addressViewModel.Endpoint != null
            ? addresses.FindIndex(x => x.SameTarget(addressViewModel.Endpoint))
            : -1;

        if (index >= 0)
        {
            addresses[index] = newEndpoint;
        }
        else
        {
            if (!addresses.Any(x => x.SameTarget(newEndpoint)))
            {
                addresses.Add(newEndpoint);
            }
        }

        Room.ConnectionAddresses = addresses;

        // у хоста кастомные адреса хранятся отдельно, чтобы пережить rehost
        if (IsHost)
        {
            var customEndpoints = Room.LocalRoomSettings.CustomEndpoints.ToList();
            var customIndex = addressViewModel.Endpoint != null
                ? customEndpoints.FindIndex(x => x.SameTarget(addressViewModel.Endpoint))
                : -1;

            if (customIndex >= 0)
            {
                customEndpoints[customIndex] = newEndpoint;
                customEndpoints = customEndpoints
                    .Where((x, i) => i == customIndex || !x.SameTarget(newEndpoint))
                    .ToList();
            }
            else if (!customEndpoints.Any(x => x.SameTarget(newEndpoint)))
            {
                customEndpoints.Add(newEndpoint);
            }

            Room.LocalRoomSettings.CustomEndpoints = customEndpoints;
        }

        RenderConnectionAddresses();
    }

    /// <summary>
    /// Убрать несохранённую строку нового адреса
    /// </summary>
    public void CancelNewAddress(ConnectionAddressViewModel addressViewModel)
    {
        ConnectionAddresses.Remove(addressViewModel);
    }

    private void RenderConnectionAddresses()
    {
        ConnectionAddresses.Clear();

        var firstAddress = Room.ConnectionAddresses.FirstOrDefault();

        foreach (var address in Room.ConnectionAddresses)
        {
            ConnectionAddresses.Add(new ConnectionAddressViewModel(address, clipboard, this, false, address != firstAddress));
        }

        ChosenConnectAddress = ChosenConnectAddress?.Endpoint is null
            ? null
            : ConnectionAddresses.FirstOrDefault(x => x.Endpoint != null && x.Endpoint.SameTarget(ChosenConnectAddress.Endpoint));
    }

    #endregion

    /// <summary>
    /// Пересортировать участников в зависимости от того
    /// </summary>
    public void ResortOnlineParticipants()
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(ResortOnlineParticipants);
            return;
        }
        RoomParticipants.SortBy(x => x.ParticipantLastSeenAt);
    }

    /// <summary>
    /// Обновить пинг
    /// </summary>
    public void UpdatePing(int pingMs) => Ping = pingMs;

    /// <summary>
    /// Открыть чёрный список участников
    /// </summary>
    [RelayCommand]
    private async Task ShowBannedList()
        => await dialogService.ShowDialogAsync<BannedParticipantsViewModel>(x => x.Init(roomId));

    /// <summary>
    /// Обновить список участников
    /// </summary>
    public void UpdateParticipantFlow(IEnumerable<Participant> participants)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => UpdateParticipantFlow(participants));
            return;
        }

        RoomParticipants.Clear();

        foreach (var participant in participants)
        {
            var card = new ParticipantCardViewModel(participant,
                featureCollection.Core.EventBus,
                roomId,
                isHost: participant.Id == Room.HostParticipant.Id,
                isSelf: participant.Id == localParticipant.Id,
                asHost: localParticipant.Id == Room.HostParticipant.Id);

            card.OnPrivateChatMenuStripClicked += (selected, _) =>
            {
                foreach (var participantCard in RoomParticipants.Where(participantCard => participantCard.ParticipantId != participant.Id))
                {
                    participantCard.IsSelected = false;
                }

                PrivateChatParticipantId = selected ? participant.Id : null;
            };

            card.OnKickParticipantClicked += async void (_) =>
            {
                var kickVm = await dialogService.ShowDialogAsync<ParticipantKickViewModel>(x => x.ParticipantName = participant.Name);

                if (kickVm! != true)
                {
                    return;
                }

                try
                {
                    await featureCollection.Chat.ChatRoomService.KickParticipantAsync(roomId,
                        participant.Id, kickVm!.Reason, appCts.Token);
                }
                catch (Exception ex)
                {
                    InAppNotifier.Error(ex.Message);
                }
            };

            card.OnBanParticipantClicked += async void (_) =>
            {
                var ipKnown = featureCollection.Chat.ChatRoomService.ParticipantIpAddressIsKnown(roomId, participant.Id);
                var banVm = await dialogService.ShowDialogAsync<ParticipantBanViewModel>(x => x.InitializeForBan(participant.Name, ipKnown));

                if (banVm! != true)
                {
                    return;
                }

                try
                {
                    await featureCollection.Chat.ChatRoomService.BanParticipantAsync(roomId,
                        participant.Id, participant.Name, banVm!.Reason, banVm.SelectedValue, banVm.BanByIp, appCts.Token);
                }
                catch (Exception ex)
                {
                    InAppNotifier.Error(ex.Message);
                }
            };

            RoomParticipants.Add(card);

            var selfIsAdmin = Room.CurrentParticipants
                .FirstOrDefault(p => p.Id == localParticipant.Id)?.Role == ParticipantRole.Admin;
            card.SetSelfIsAdmin(selfIsAdmin);

            card.OnRunCommandsClicked += async void (_) =>
                await dialogService.ShowSingleAsync<HostConsoleViewModel>(x =>
                {
                    x.Init(roomId);
                    x.OnCommandSent = command => featureCollection.Core.AdminCommands.SendCommandAsync(roomId, command, appCts.Token);
                });

            card.OnGrantAdminClicked += async void (_) =>
            {
                try
                {
                    await featureCollection.Core.Roles.SetRoleAsync(roomId, participant.Id, ParticipantRole.Admin, appCts.Token);
                }
                catch (Exception ex)
                {
                    InAppNotifier.Error(ex.Message);
                }
            };

            card.OnRevokeAdminClicked += async void (_) =>
            {
                try
                {
                    await featureCollection.Core.Roles.SetRoleAsync(roomId, participant.Id, ParticipantRole.Member, appCts.Token);
                }
                catch (Exception ex)
                {
                    InAppNotifier.Error(ex.Message);
                }
            };
        }

        UpdateParticipantsInfo();
    }

    /// <summary>
    /// Обновить строки лимитов комнаты
    /// </summary>
    private void UpdateLimitsInfo(RoomLimits? limits)
    {
        var effectiveLimits = limits ?? new RoomLimits();

        SlowModeInfo = effectiveLimits.SlowModeSeconds > 0
            ? $"{effectiveLimits.SlowModeSeconds} сек"
            : "Отключён";
        MessageLengthInfo = FormatLimit(effectiveLimits.MaxMessageLength, symbolWord: "символов");
        HistoryInfo = effectiveLimits.MaxHistoryMessages > 0
            ? $"{effectiveLimits.MaxHistoryMessages} последних сообщений"
            : "Без ограничения";
        FilesInfo = $"Размер файла {FormatLimitBytes(effectiveLimits.MaxFileSizeBytes)}"
            + Environment.NewLine + $"Хранилище {FormatLimitBytes(effectiveLimits.MaxTotalStorageBytes)}"
            + Environment.NewLine + $"Файлов {FormatLimit(effectiveLimits.MaxFileCount, "шт")}"
            + Environment.NewLine + $"Передач {FormatLimit(effectiveLimits.MaxActiveTransfers, "шт")}";
        SessionsInfo = FormatLimit(effectiveLimits.MaxActiveSessions, "шт");
        FeaturesInfo = $"Звонки: {(effectiveLimits.CallsAllowed ? "разрешены" : "запрещены")}"
            + Environment.NewLine + $"Демонстрация: {(effectiveLimits.ScreenDemoAllowed
                ? $"разрешена ({QualityName(effectiveLimits.ScreenDemoQuality)})"
                : "запрещена")}";
    }

    /// <summary>
    /// Форматировать числовой лимит
    /// </summary>
    private static string FormatLimit(int value, string symbolWord)
        => value > 0 ? $"{value} {symbolWord}" : "без ограничения";

    /// <summary>
    /// Форматировать размер в байтах
    /// </summary>
    private static string FormatLimitBytes(long bytes)
        => bytes > 0 ? $"{bytes / (1024 * 1024)} МБ" : "без ограничения";

    /// <summary>
    /// Русское название качества демонстрации
    /// </summary>
    private static string QualityName(RoomScreenDemoQuality quality) => quality switch
    {
        RoomScreenDemoQuality.Low => "низкое качество",
        RoomScreenDemoQuality.High => "высокое качество",
        _ => "среднее качество",
    };

    /// <summary>
    /// Закрыть страницу
    /// </summary>
    [RelayCommand]
    private void CloseAsync() => CloseView(this);
}
