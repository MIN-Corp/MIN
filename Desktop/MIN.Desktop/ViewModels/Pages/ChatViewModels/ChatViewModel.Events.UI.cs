using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Collections;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Models;
using MIN.Desktop.Contracts.Enums;
using MIN.Desktop.Contracts.Models.ReferenceCommands.Layout;
using MIN.Desktop.Infrastructure.Extensions;
using MIN.Desktop.Infrastructure.Services;
using MIN.Desktop.ViewModels.Cards;
using MIN.Desktop.ViewModels.Modals;
using MIN.Desktop.Views;
using Timer = System.Timers.Timer;

namespace MIN.Desktop.ViewModels.Pages.ChatViewModels;

/// <summary>
/// Методы использования сервисов для чата
/// </summary>
public partial class ChatViewModel
{
    private readonly Timer typingTimer = new() { Interval = 3000 };
    private readonly DispatcherTimer slowModeTimer = new(TimeSpan.FromSeconds(1), DispatcherPriority.Background, Dispatcher.UIThread);
    private bool isParentWindowActive = true;
    private bool isParentWindowClosed = true;
    private int? activeVoiceChatSubroomId;

    private OnlineStatus? pendingStatus;
    private OnlineStatus? lastSentStatus;
    private DateTime lastStatusSentAt = DateTime.MinValue;
    private readonly DispatcherTimer statusFlushTimer = new(TimeSpan.FromSeconds(1), DispatcherPriority.Background, Dispatcher.UIThread);

    [ObservableProperty]
    public partial int CaretIndex { get; set; }

    // Updating

    [ObservableProperty]
    public partial bool IsUpdatingNetwork { get; set; }

    [ObservableProperty]
    public partial bool IsCancelingUpdatingNetwork { get; set; }

    private CancellationTokenSource? updatingRoomCts;

    // Voice chat

    private readonly DispatcherTimer callTimer = new(TimeSpan.FromSeconds(1), DispatcherPriority.Background, Dispatcher.UIThread);
    private DateTime callStartedAt;

    /// <summary>
    /// Список участников в звонке
    /// </summary>
    public AvaloniaList<ParticipantVoiceCardViewModel> VoiceChatParticipants { get; } = [];

    /// <summary>
    /// Активен ли сейчас звонок
    /// </summary>
    [ObservableProperty]
    public partial bool IsVoiceChatActive { get; set; }

    partial void OnIsVoiceChatActiveChanged(bool value)
        => IsVoiceChatActiveChanged?.Invoke(value);

    /// <summary>
    /// Голосовой чат начался/закончился
    /// </summary>
    public Action<bool>? IsVoiceChatActiveChanged { get; set; }

    /// <summary>
    /// Находится ли локальный пользователь в звонке
    /// </summary>
    [ObservableProperty]
    public partial bool IsInVoiceChat { get; set; }

    /// <summary>
    /// Выключен ли у пользователя микрофон
    /// </summary>
    [ObservableProperty]
    public partial bool IsMuted { get; set; }

    /// <summary>
    /// Длительность звонка (если он идёт)
    /// </summary>
    [ObservableProperty]
    public partial TimeSpan CallDuration { get; set; }

    /// <summary>
    /// Поддерживает ли текущая платформа демонстрацию экрана
    /// </summary>
    [ObservableProperty]
    public partial bool CanShareScreen { get; set; }

    /// <summary>
    /// Демонстрирует ли или смотрит экран локальный пользователь прямо сейчас
    /// </summary>
    [ObservableProperty]
    public partial bool IsSharingScreen { get; set; }

    partial void OnIsSharingScreenChanged(bool value)
        => IsSharingScreenChanged?.Invoke();

    /// <summary>
    /// Вид модельки демонстрации поменялся
    /// </summary>
    public Action? IsSharingScreenChanged { get; set; }

    /// <summary>
    /// Поток демонстрации вынесен в отдельное окно (встроенная область показывает заглушку)
    /// </summary>
    [ObservableProperty]
    public partial bool IsStreamPoppedOut { get; set; }

    partial void OnIsStreamPoppedOutChanged(bool value)
        => IsStreamPoppedOutChanged?.Invoke();

    /// <summary>
    /// Вид модельки демонстрации поменялся
    /// </summary>
    public Action? IsStreamPoppedOutChanged { get; set; }

    /// <summary>
    /// Активный поток демонстрации, показываемый во встроенной области
    /// </summary>
    [ObservableProperty]
    public partial ScreenDemoStreamViewModel? ActiveStreamViewModel { get; set; }

    #region Layouting

    [ObservableProperty]
    public partial WindowLayout CurrentLayout { get; private set; }

    private void InitializeLayoutStyles()
    {
        if (parentWindow is MainWindow mainWindow)
        {
            CurrentLayout = mainWindow.CurrentLayout;
        }

        this.RegisterMessageListener<LayoutModeChangedReferenceCommand, ChatViewModel>((msg, _) =>
            CurrentLayout = msg.Layout);
    }

    private void InitializeDemoWindows()
    {
        screenDemoWindowsService.DemoWindowClosed += OnDemoWindowClosed;
    }

    [RelayCommand]
    private void ToggleRightSideBar()
    {
        if (!chatSideBarViewModel.IsOpened)
        {
            ChangeView(chatSideBarViewModel);
        }
        else
        {
            chatSideBarViewModel.CloseView(this);
        }
    }

    [RelayCommand]
    private void ShowLeftSideBar()
    {
        ChangeView(mainSideBarViewModel);
    }

    #endregion

    #region Timers

    private void InitializeTimers()
    {
        typingTimer.Elapsed += (_, _) => OnTypingTimerStop();
        callTimer.Tick += OnCallTimerTick;
        slowModeTimer.Tick += OnSlowModeTimerTick;
        statusFlushTimer.Tick += OnStatusFlushTimerTick;
    }

    private void OnTypingTimerStop()
    {
        typingTimer.Stop();

        if (IsOnline)
        {
            _ = SendSelfStatusChangedMessage(GetRestingStatus());
        }
    }

    private async void OnStatusFlushTimerTick(object? sender, EventArgs e)
    {
        statusFlushTimer.Stop();

        if (pendingStatus is not { } status)
        {
            return;
        }

        pendingStatus = null;
        await SendStatusNow(status);
    }

    private void OnCallTimerTick(object? sender, EventArgs e)
        => CallDuration = DateTime.Now - callStartedAt;

    private OnlineStatus GetRestingStatus() => isParentWindowActive
            ? OnlineStatus.Online
            : OnlineStatus.Offline;

    /// <summary>
    /// Тик обратного отсчёта медленного режима
    /// </summary>
    private void OnSlowModeTimerTick(object? sender, EventArgs e)
    {
        SlowModeRemaining = SlowModeRemaining - TimeSpan.FromSeconds(1);

        if (SlowModeRemaining > TimeSpan.Zero)
        {
            return;
        }

        SlowModeRemaining = TimeSpan.Zero;
        slowModeTimer.Stop();
    }

    #endregion

    #region Chat action events

    [RelayCommand]
    private async Task UploadFileClick()
    {
        var files = await parentWindow.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Выберите файл",
            AllowMultiple = true,
            FileTypeFilter =
            [
                new FilePickerFileType("Все файлы") { Patterns = ["*.*"] },
                new FilePickerFileType("Изображения") { Patterns = ["*.png", "*.jpg", "*.jpeg"] },
            ]
        });

        foreach (var file in files)
        {
            UploadFile(file.Path.LocalPath);
        }
    }

    [RelayCommand]
    private async Task StartSessionClick()
    {
        await featureCollection.Sessions.Scanner.ScanAsync(roomCts.Token);

        if (!IsHost && featureCollection.Sessions.Scanner.DownloadedSessions.Count == 0)
        {
            InAppNotifier.Info("У вас не установлена ни одна сессия!");
            return;
        }

        var choosingForm = await dialogService.ShowDialogAsync<SessionChoosingViewModel>(vm =>
        {
            vm.Initialize(IsHost);
        });

        if (choosingForm! == true)
        {
            if (choosingForm!.IsTunnelCreationRequested)
            {
                var sessionCreationForm = await dialogService.ShowDialogAsync<CreateTunnelSessionViewModel>();
                if (sessionCreationForm! == true)
                {
                    await SendTunnelSessionStartMessage(sessionCreationForm!.Name, sessionCreationForm.Port, sessionCreationForm.MaxPlayers,
                        sessionCreationForm.Version, sessionCreationForm.Thumbnail);
                }
                return;
            }

            await SendSessionStartMessage(choosingForm.SelectedSession!);
        }
    }

    [RelayCommand]
    private async Task StartVoiceCallClick()
        => await SendVoiceCallStartMessage();

    [RelayCommand]
    private async Task JoinVoiceCall()
    {
        if (activeVoiceChatSubroomId == null)
        {
            return;
        }

        await OnVoiceCallJoinRequested(activeVoiceChatSubroomId.Value);
    }

    private void MoveStreamingParticipantFirst(Guid sharerId)
    {
        var card = VoiceChatParticipants.FirstOrDefault(x => x.ParticipantId == sharerId);

        if (card == null || VoiceChatParticipants.IndexOf(card) == 0)
        {
            return;
        }

        VoiceChatParticipants.Remove(card);
        VoiceChatParticipants.Insert(0, card);
    }

    [RelayCommand]
    private async Task DemonstrateScreen()
    {
        var ownDemo = featureCollection.ScreenDemo.State.GetOwnDemo(RoomId, localParticipant.Id);

        if (ownDemo != null)
        {
            await StopSharingScreen();
            return;
        }

        var picked = await dialogService.ShowDialogAsync<ScreenDemoSourcePickerViewModel>();

        if (!picked || picked?.SelectedSource == null)
        {
            return;
        }

        await featureCollection.ScreenDemo.Chat.StartDemoAsync(RoomId, picked.SelectedSource, picked.WithSound, roomCts.Token);
    }

    /// <summary>
    /// Вынести активный поток в отдельное окно
    /// </summary>
    [RelayCommand]
    private void PopoutActiveStream()
    {
        if (ActiveStreamViewModel == null || IsStreamPoppedOut)
        {
            return;
        }

        IsStreamPoppedOut = true;

        if (ActiveStreamViewModel.IsOwnStream)
        {
            screenDemoWindowsService.ShowPreviewWindow(RoomId, ActiveStreamViewModel.SubRoomId);
        }
        else
        {
            screenDemoWindowsService.ShowViewerWindow(RoomId, ActiveStreamViewModel.SubRoomId, ActiveStreamViewModel.SharerId);
        }
    }

    private void OnDemoWindowClosed(Guid roomId, int subRoomId)
    {
        if (roomId == RoomId)
        {
            IsStreamPoppedOut = false;
        }
    }

    /// <summary>
    /// Синхронизировать карточки участников с состоянием демонстраций
    /// и пересчитать активный поток: просматриваемый ?? Собственный
    /// </summary>
    private void UpdateActiveStream()
    {
        var activeDemos = featureCollection.ScreenDemo.State.GetActiveDemos(RoomId);
        var selfId = localParticipant.Id;

        foreach (var card in VoiceChatParticipants)
        {
            var demo = activeDemos.FirstOrDefault(x => x.Sharer.Id == card.ParticipantId);

            card.IsStreaming = demo != null;
            card.DemoSubRoomId = demo?.SubRoomId;
            card.IsWatchingDemo = demo != null && demo.ViewerIds.Contains(selfId);
        }

        var watchedCard = VoiceChatParticipants.FirstOrDefault(x => x.IsWatchingDemo);
        var ownCard = VoiceChatParticipants.FirstOrDefault(x => x.IsSelf && x.IsStreaming);
        var activeCard = watchedCard ?? (IsSharingScreen ? ownCard : null);

        if (activeCard == null)
        {
            ActiveStreamViewModel?.Dispose();
            ActiveStreamViewModel = null;
            return;
        }

        var isOwn = activeCard.IsSelf;
        var subRoomId = activeCard.DemoSubRoomId!.Value;

        if (ActiveStreamViewModel != null
            && ActiveStreamViewModel.SubRoomId == subRoomId
            && ActiveStreamViewModel.IsOwnStream == isOwn)
        {
            return;
        }

        ActiveStreamViewModel?.Dispose();

        ActiveStreamViewModel = isOwn
            ? new ScreenDemoStreamViewModel(RoomId, subRoomId, activeCard.ParticipantId, featureCollection.ScreenDemo.Transmitter)
            : new ScreenDemoStreamViewModel(RoomId, subRoomId, activeCard.ParticipantId, featureCollection.ScreenDemo.Playback);
    }

    [RelayCommand]
    private async Task ToggleMute()
    {
        if (IsMuted)
        {
            await OnUnmuteSelfRequested();
        }
        else
        {
            await OnMuteSelfRequested();
        }
        IsMuted = !IsMuted;
    }

    [RelayCommand]
    private async Task LeaveVoiceCall()
    {
        if (activeVoiceChatSubroomId == null)
        {
            return;
        }

        await OnVoiceCallLeaveRequested(activeVoiceChatSubroomId.Value);
    }

    #endregion

    #region Button event attachment

    [RelayCommand]
    private async Task LeaveRoom()
    {
        if (IsHost && room.CurrentParticipants.Any(x => x.CurrentStatus == OnlineStatus.Online && x.Id != localParticipant.Id))
        {
            bool confirmation = await dialogService.ShowDialogAsync<DialogBoxViewModel>(model =>
            {
                model.Title = $"Закрытие комнаты {room.Name}";
                model.Description = "Вы точно хотите закрыть комнату? "
                + "\nПоскольку вы - хост, вы остановите комнату для всех участников.";
                model.ButtonOptions = ButtonOptions.YesNo;
            });

            if (!confirmation)
            {
                return;
            }
        }

        await Disconnect(false);
    }

    [RelayCommand]
    private async Task ForgetRoom()
    {
        bool confirmation = await dialogService.ShowDialogAsync<DialogBoxViewModel>(model =>
        {
            model.Title = $"Удаление комнаты {room.Name}";
            model.Description = "Вы точно хотите удалить комнату? "
            + "\nЭто удалит всю историю сообщений.";
            model.ButtonOptions = ButtonOptions.YesNo;
        });

        if (!confirmation)
        {
            return;
        }

        await Disconnect(true);
    }

    [RelayCommand]
    private async Task EditRoom()
    {
        var editFormResult = await dialogService.ShowDialogAsync<CreateRoomViewModel>(vm =>
        {
            vm.InitializeWithRoom(new RoomInfo(room), room.LocalRoomSettings.NetworkOptions);
        });

        if (editFormResult == true)
        {
            IsUpdatingNetwork = true;
            updatingRoomCts = CancellationTokenSource.CreateLinkedTokenSource(roomCts.Token);

            try
            {
                switch (editFormResult.PasswordAction)
                {
                    case RoomPasswordChange.Set:
                        await featureCollection.Core.Lifecycle.UpdateRoomPasswordAsync(room.Id, editFormResult.NewPassword, updatingRoomCts.Token);
                        break;
                    case RoomPasswordChange.Clear:
                        await featureCollection.Core.Lifecycle.UpdateRoomPasswordAsync(room.Id, null, updatingRoomCts.Token);
                        break;
                    case RoomPasswordChange.Keep:
                        break;
                    default:
                        throw new ArgumentOutOfRangeException();
                }

                editFormResult.Room.HasPassword = editFormResult.PasswordAction switch
                {
                    RoomPasswordChange.Set => true,
                    RoomPasswordChange.Clear => false,
                    _ => room.HasPassword,
                };

                await featureCollection.Core.Room.UpdateNetworkOutOfSettings(editFormResult.Room,
                    editFormResult.NetworkOptions,
                    updatingRoomCts.Token);

                await featureCollection.Discovery.Service.ManageDiscoveryOutOfSettings(editFormResult.Room,
                    room.ConnectionAddresses,
                    editFormResult.NetworkOptions,
                    room.LocalRoomSettings.NetworkOptions,
                    updatingRoomCts.Token);

                if (editFormResult.Room.Name != room.Name
                    || editFormResult.Room.MaximumParticipants != room.MaximumParticipants
                    || editFormResult.Room.Limits != room.Limits
                    || editFormResult.Room.Rules != room.Rules)
                {
                    await featureCollection.Core.Room.SendUpdatedRoomInfoAsync(editFormResult.Room, room.ConnectionAddresses, updatingRoomCts.Token);
                }

                room.Rules = editFormResult.Room.Rules;

                chatSideBarViewModel.UpdateStats(room);
                InAppNotifier.Success("Комната успешно была обновлена!");
            }
            catch (OperationCanceledException)
            {
                InAppNotifier.Info("Обновление комнаты было отменено");
            }
            catch (Exception ex)
            {
                InAppNotifier.Error(ex.Message);
            }
            finally
            {
                IsUpdatingNetwork = false;
                IsCancelingUpdatingNetwork = false;
                updatingRoomCts = null;
            }
        }
    }

    [RelayCommand]
    private async Task CancelRoomUpdate()
    {
        IsCancelingUpdatingNetwork = true;

        if (updatingRoomCts != null)
        {
            await updatingRoomCts.CancelAsync();
        }
    }

    #endregion

    #region MessageTextBox events

    [RelayCommand]
    private void MessageTextChanged()
    {
        if (!IsOnline)
        {
            return;
        }

        if (string.IsNullOrEmpty(SendingMessage))
        {
            OnTypingTimerStop();
        }
        else
        {
            if (!typingTimer.Enabled)
            {
                _ = SendSelfStatusChangedMessage(OnlineStatus.Typing);
            }

            typingTimer.Stop();
            typingTimer.Start();
        }
    }

    #endregion

    #region Parent form events

    private void InitializeParentFormWindowStateEvents()
    {
        parentWindow.Activated += Parent_Activated;
        parentWindow.Deactivated += Parent_Deactivate;
        mainWindowViewModel.OnMinimizedToTray += Parent_OnMinimizedToTray;
    }

    private void DisableAllConnectionActions()
    {
        ClearTypingStatus();

        VoiceChatParticipants.Clear();
        IsMuted = false;
        typingTimer.Stop();
        callTimer.Stop();
        activeVoiceChatSubroomId = null;
        IsInVoiceChat = false;
        IsVoiceChatActive = false;
        IsSharingScreen = false;
        IsStreamPoppedOut = false;

        parentWindow.Activated -= Parent_Activated;
        parentWindow.Deactivated -= Parent_Deactivate;
        mainWindowViewModel.OnMinimizedToTray -= Parent_OnMinimizedToTray;

        screenDemoWindowsService.DemoWindowClosed -= OnDemoWindowClosed;
        ActiveStreamViewModel?.Dispose();

        featureCollection.Helper.NotificationService.OnNotificationClick -= OnNotificationClick;
        featureCollection.Helper.NotificationService.NotificationTurnOffClicked -= NotificationTurnOffClicked;
    }

    private async void Parent_Deactivate(object? sender, EventArgs e)
    {
        typingTimer.Stop();
        await SendSelfStatusChangedMessage(OnlineStatus.Offline);
        isParentWindowActive = false;
    }

    private async void Parent_Activated(object? sender, EventArgs e)
    {
        await SendSelfStatusChangedMessage(OnlineStatus.Online);
        isParentWindowClosed = false;
        isParentWindowActive = true;
    }

    private void Parent_OnMinimizedToTray() => isParentWindowClosed = true;

    [RelayCommand]
    private async Task PasteData() => await PasteDataFromClipboard();

    [RelayCommand]
    private async Task PasteDataWithText() => await PasteDataFromClipboard(true);

    private async Task PasteDataFromClipboard(bool includingText = false)
    {
        var clipboard = parentWindow.Clipboard;

        if (clipboard == null)
        {
            return;
        }

        var formats = await clipboard.GetDataFormatsAsync();

        if (formats.Contains(DataFormat.File))
        {
            if (await clipboard.TryGetFilesAsync() is IEnumerable<IStorageItem> files)
            {
                foreach (var file in files)
                {
                    if (!string.IsNullOrEmpty(file.Path.AbsolutePath))
                    {
                        UploadFile(file.Path.AbsolutePath);
                    }
                }
                return;
            }
        }

        if (includingText)
        {
            if (formats.Contains(DataFormat.Text))
            {
                if (await clipboard.TryGetTextAsync() is { } text)
                {
                    SendingMessage = SendingMessage.Insert(CaretIndex, text);
                    CaretIndex += text.Length;
                    return;
                }
            }
        }

        var image = await clipboard.TryGetBitmapAsync();
        if (image != null)
        {
            var timestamp = DateTime.Now.ToString("yyyy-dd-MM-HH-mm-ss-fffff");
            var tempPath = Path.Combine(Path.GetTempPath(), $"clipboard_{timestamp}.png");
            image.Save(tempPath);
            UploadFile(tempPath);
        }
    }

    #endregion

    #region Drag

    [RelayCommand]
    private void DropFiles(List<string> paths)
    {
        foreach (var path in paths)
        {
            UploadFile(path);
        }
    }

    #endregion
}
