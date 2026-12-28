using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MIN.Common.Core.Contracts.Interfaces;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Registries.Models;
using MIN.Core.Transport.Contracts.Interfaces;
using MIN.Desktop.Contracts.Constants;
using MIN.Desktop.Contracts.Enums;
using MIN.Desktop.Contracts.Models;
using MIN.Desktop.Infrastructure.Services;
using MIN.Desktop.Infrastructure.Validators;
using MIN.Desktop.ViewModels.Cards;
using MIN.Desktop.ViewModels.Modals;
using MIN.Desktop.ViewModels.Windows;
using MIN.FileTransfer.Messaging;
using MIN.Sessions.Core.Messaging.OutOfSubRoom;
using MIN.Sessions.Core.Services.Contracts.Models;

namespace MIN.Desktop.ViewModels.Pages.ChatViewModels;

/// <summary>
/// Методы использования сервисов для чата
/// </summary>
public partial class ChatViewModel
{
    private readonly Window parentWindow = MainWindowViewModel.GetWindow()!;
    private CancellationTokenSource? createRoomCts;
    private CancellationTokenSource? reconnectRoomCts;
    private Guid? replyToPreviewId;

    /// <summary>
    /// Сохранённые адреса для выбора подключения
    /// </summary>
    public AvaloniaList<ConnectionAddressViewModel> ConnectableAddresses => chatSideBarViewModel.ConnectionAddresses;

    /// <summary>
    /// Идёт подключение
    /// </summary>
    [ObservableProperty]
    public partial bool IsConnecting { get; set; }

    /// <summary>
    /// Идёт рехостинг
    /// </summary>
    [ObservableProperty]
    public partial bool IsRehosting { get; set; }

    /// <summary>
    /// Превью ответа на вопрос (просто показать в строчке описание сообщения)
    /// </summary>
    [ObservableProperty]
    public partial string? ReplyToPreview { get; set; }

    /// <summary>
    /// Максимальное количество символов для отправки
    /// </summary>
    [ObservableProperty]
    public partial int MaxMessageLength { get; set; } = DesktopConstants.MaximumAvailableTextMessageSize;

    /// <summary>
    /// Разрешены ли звонки в комнате
    /// </summary>
    [ObservableProperty]
    public partial bool CallsAllowed { get; set; } = true;

    /// <summary>
    /// Разрешена ли демонстрация экрана в комнате
    /// </summary>
    [ObservableProperty]
    public partial bool ScreenDemoAllowed { get; set; } = true;

    /// <summary>
    /// Остаток медленного режима (пока больше нуля — отправка запрещена)
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendMessageCommand))]
    public partial TimeSpan SlowModeRemaining { get; set; }

    /// <summary>
    /// Идёт ли медленный режим прямо сейчас
    /// </summary>
    public bool IsSlowModeActive => SlowModeRemaining > TimeSpan.Zero;

    partial void OnSlowModeRemainingChanged(TimeSpan value)
    {
        OnPropertyChanged(nameof(IsSlowModeActive));
    }

    /// <summary>
    /// Отправляемое сообщение в textBox
    /// </summary>
    [ObservableProperty]
    [NotifyDataErrorInfo]
    [MaxTextLength]
    [NotifyCanExecuteChangedFor(nameof(SendMessageCommand))]
    public partial string SendingMessage { get; set; } = string.Empty;

    partial void OnMaxMessageLengthChanged(int value)
    {
        ValidateAllProperties();
        SendMessageCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(MessageLengthCounter));
        OnPropertyChanged(nameof(IsMessageLengthExceeded));
    }

    /// <summary>
    /// Счётчик длины сообщения вида «символов / максимум»
    /// </summary>
    public string MessageLengthCounter => $"{SendingMessage.Length} / {MaxMessageLength}";

    /// <summary>
    /// Превышает ли набираемое сообщение лимит длины
    /// </summary>
    public bool IsMessageLengthExceeded => SendingMessage.Length > MaxMessageLength;

    /// <summary>
    /// Показывать ли счётчик длины
    /// </summary>
    public bool IsMessageLengthCounterVisible => SendingMessage.Length > 0;

    partial void OnSendingMessageChanged(string value)
    {
        OnPropertyChanged(nameof(MessageLengthCounter));
        OnPropertyChanged(nameof(IsMessageLengthExceeded));
        OnPropertyChanged(nameof(IsMessageLengthCounterVisible));
    }

    private void InitializeNotifications()
    {
        featureCollection.Helper.NotificationService.OnNotificationClick += OnNotificationClick;
        featureCollection.Helper.NotificationService.NotificationTurnOffClicked += NotificationTurnOffClicked;
    }

    private void OnNotificationClick()
    {
        if (isParentWindowClosed || !parentWindow.IsVisible)
        {
            Dispatcher.UIThread.Post(App.RequestShowMainWindow);
        }
        if (parentWindow.WindowState == WindowState.Minimized)
        {
            parentWindow.WindowState = WindowState.Normal;
        }
        parentWindow.Focus();
        parentWindow.Activate();
    }

    private void NotificationTurnOffClicked()
    {
        room.LocalRoomSettings.NotificationsEnabled = false;
        chatSideBarViewModel.NotificationsEnabled = false;
    }

    private void NotifyIfNeeded(IDescribable describable)
    {
        if (room.LocalRoomSettings.NotificationsEnabled
            && (parentWindow.WindowState == WindowState.Minimized || !isParentWindowActive))
        {
            featureCollection.Helper.NotificationService.Notify(describable, room.Name);
        }
    }

    private void NotifyIfNeeded(string message)
    {
        if (room.LocalRoomSettings.NotificationsEnabled
            && (parentWindow.WindowState == WindowState.Minimized || !isParentWindowActive))
        {
            featureCollection.Helper.NotificationService.Notify(message, room.Name);
        }
    }

    private void SetReplyTo(IMessage message)
    {
        replyToPreviewId = message.Id;
        ReplyToPreview = (message as IDescribable)?.GetDescription();
    }

    [RelayCommand]
    private void ResetReplyTo()
    {
        replyToPreviewId = null;
        ReplyToPreview = null;
    }

    private async Task OnDownloadRequested(FileMetadataMessage fileMetadata)
    {
        await featureCollection.Chat.ChatFileService.RequestFileDownloadAsync(RoomId,
            fileMetadata,
            roomCts.Token
        );
    }

    private async Task OnSessionJoinRequested(SessionReadyMessage sessionReadyMessage)
    {
        try
        {
            await featureCollection.Chat.ChatSessionService.SendSessionJoinRequest(RoomId,
                sessionReadyMessage,
                roomCts.Token
            );
        }
        catch (DirectoryNotFoundException e)
        {
            InAppNotifier.Error(e.Message);
        }
    }

    private async Task OnVoiceCallJoinRequested(int subRoomId)
    {
        try
        {
            await featureCollection.Chat.ChatVoiceService.JoinCallAsync(RoomId, subRoomId, roomCts.Token);
        }
        catch (Exception e)
        {
            InAppNotifier.Error(e.Message);
        }
    }

    /// <summary>
    /// Завершить собственную демонстрацию
    /// </summary>
    [RelayCommand]
    private async Task StopSharingScreen()
    {
        var ownDemo = featureCollection.ScreenDemo.ScreenDemoState.GetOwnDemo(RoomId, localParticipant.Id);

        if (ownDemo == null)
        {
            return;
        }

        await featureCollection.Chat.ChatScreenDemoService.EndDemoAsync(RoomId, ownDemo.SubRoomId, roomCts.Token);
    }

    /// <summary>
    /// Смотреть демонстрацию (можно смотреть только одну одновременно)
    /// </summary>
    [RelayCommand]
    private async Task JoinScreenDemo(int subRoomId)
    {
        var selfId = localParticipant.Id;
        var demos = featureCollection.ScreenDemo.ScreenDemoState.GetActiveDemos(RoomId);

        var target = demos.FirstOrDefault(x => x.SubRoomId == subRoomId);

        if (target == null)
        {
            return;
        }

        if (target.ViewerIds.Contains(selfId))
        {
            return;
        }

        var watched = demos.FirstOrDefault(x => x.ViewerIds.Contains(selfId) && x.SubRoomId != subRoomId);

        if (watched != null)
        {
            // правило одной демонстрации: сначала выходим из текущей
            await featureCollection.Chat.ChatScreenDemoService.LeaveDemoAsync(RoomId, watched.SubRoomId, roomCts.Token);
        }

        await featureCollection.Chat.ChatScreenDemoService.JoinDemoAsync(RoomId, subRoomId, roomCts.Token);
    }

    /// <summary>
    /// Покинуть чужую демонстрацию из панели звонка
    /// </summary>
    [RelayCommand]
    private async Task LeaveScreenDemo(int subRoomId)
    {
        var demo = featureCollection.ScreenDemo.ScreenDemoState.GetDemo(RoomId, subRoomId);

        if (demo == null || !demo.ViewerIds.Contains(localParticipant.Id))
        {
            return;
        }

        await featureCollection.Chat.ChatScreenDemoService.LeaveDemoAsync(RoomId, subRoomId, roomCts.Token);
    }

    private async Task OnMuteSelfRequested()
    {
        if (activeVoiceChatSubroomId != null)
        {
            await featureCollection.Voice.MuteService.MuteSelf(RoomId, activeVoiceChatSubroomId.Value, roomCts.Token);
        }
    }

    private async Task OnUnmuteSelfRequested()
    {
        if (activeVoiceChatSubroomId != null)
        {
            await featureCollection.Voice.MuteService.UnmuteSelf(RoomId, activeVoiceChatSubroomId.Value, roomCts.Token);
        }
    }

    private void OnMuteParticipantRequested(Guid participantId)
        => featureCollection.Voice.MuteService.MuteParticipant(participantId);

    private void OnUnmuteParticipantRequested(Guid participantId)
        => featureCollection.Voice.MuteService.UnmuteParticipant(participantId);

    private void OnNewDesiredVolumeRequested(Guid participantId, int volume)
        => featureCollection.Voice.VoicePlayback.ChangeParticipantVolume(participantId, volume);

    private async Task OnVoiceCallLeaveRequested(int subRoomId)
        => await featureCollection.Chat.ChatVoiceService.LeaveCallAsync(RoomId, subRoomId, roomCts.Token);

    private async Task RequestStateActionsAsync()
    {
        await featureCollection.Chat.ChatScreenDemoService.RequestDemoStateAsync(RoomId, roomCts.Token);
        await featureCollection.Chat.ChatVoiceService.RequestCallStateAsync(RoomId, roomCts.Token);
    }

    private async Task OnCancelRequested(FileMetadataMessage fileMetadata)
        => await featureCollection.Chat.ChatFileService.CancelFileDownloadAsync(RoomId,
            fileMetadata,
            roomCts.Token);

    private async Task OnHistoryClearRequested()
    {
        try
        {
            await featureCollection.Chat.ChatMessageService.ClearMessageHistoryAsync(RoomId, roomCts.Token);
        }
        catch (Exception ex)
        {
            InAppNotifier.Info(ex.Message);
        }
    }

    private bool IsMessageValid()
        => (!string.IsNullOrWhiteSpace(SendingMessage) || SomeFilesAttached)
           && SendingMessage.Length <= MaxMessageLength
           && SlowModeRemaining <= TimeSpan.Zero;

    private async Task SendSelfStatusChangedMessage(OnlineStatus status)
    {
        if (status == lastSentStatus && pendingStatus is null)
        {
            return;
        }

        if ((DateTime.UtcNow - lastStatusSentAt).TotalSeconds >= 1)
        {
            await SendStatusNow(status);
            return;
        }

        pendingStatus = status;
        statusFlushTimer.Start();
    }

    private async Task SendStatusNow(OnlineStatus status)
    {
        lastSentStatus = status;
        lastStatusSentAt = DateTime.UtcNow;
#if DEBUG
        try
        {
            await featureCollection.Chat.ChatStatusService.SendSelfOnlineStatusChangedAsync(RoomId,
                status,
                roomCts.Token
            );
        }
        catch
        {
            // ignored
        }

        await Task.CompletedTask;
#else
        try
        {
            await featureCollection.Chat.ChatStatusService.SendSelfOnlineStatusChangedAsync(RoomId,
                status,
                roomCts.Token
            );
        }
        catch
        {
            // ignored
        }
#endif
    }

    private async Task SendSessionStartMessage(Session session)
        => await featureCollection.Chat.ChatSessionService.SendSessionHostRequestAsync(RoomId, session, roomCts.Token);

    private async Task SendTunnelSessionStartMessage(string name, int gamePort,
       int? maximumParticipants, string? version, byte[]? thumbnailData)
        => await featureCollection.Chat.ChatSessionService.HostTunnelSessionAsync(RoomId, name, gamePort,
            maximumParticipants, version, thumbnailData, roomCts.Token);

    private async Task SendVoiceCallStartMessage()
        => await featureCollection.Chat.ChatVoiceService.StartCallAsync(RoomId, roomCts.Token);

    private async Task OnMessageDeleteRequested(Guid id)
        => await featureCollection.Chat.ChatMessageService.DeleteMessageAsync(RoomId, id, roomCts.Token);

    private async Task OnMessageEditRequested(Guid id, string newContent)
        => await featureCollection.Chat.ChatMessageService.EditTextMessageAsync(RoomId, id, newContent, roomCts.Token);

    [RelayCommand(CanExecute = nameof(IsMessageValid))]
    private async Task SendMessage()
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(SendingMessage) && AttachedFiles.Count == 0)
            {
                await featureCollection.Chat.ChatTextService.SendTextMessageAsync(RoomId,
                    SendingMessage.Trim(),
                    chatSideBarViewModel.PrivateChatParticipantId,
                    replyToPreviewId,
                    roomCts.Token
                );

                TryConsumeSlowMode();
            }

            var lastFile = AttachedFiles.LastOrDefault();

            foreach (var fileAttachment in AttachedFiles)
            {
                if (featureCollection.FileTransfer.FileHelperService.IsFileImage(fileAttachment.File.FileName))
                {
                    try
                    {
                        var format = featureCollection.FileTransfer.FileHelperService
                            .GetFileType(fileAttachment.File.FileName);

                        if (format.Equals("svg", StringComparison.OrdinalIgnoreCase))
                        {
                            using var svgBitmap = ImageHelper.SvgToBitmap(fileAttachment.File.FilePath);
                        }
                        else
                        {
                            await using var fileStream = File.OpenRead(fileAttachment.File.FilePath);
                            using var bitmap = new Bitmap(fileStream);
                        }
                    }
                    catch (Exception ex)
                    {
                        InAppNotifier.Error($"Не удалось отправить файл {fileAttachment.File.FileName}: "
                                            + "файл повреждён или имеет неподдерживаемый формат изображения.");
                        featureCollection.Helper.Logger.Log($"Не удалось загрузить файл {fileAttachment.File.FileName}: {ex.Message}");
                        return;
                    }
                }

                await featureCollection.Chat.ChatFileService.SendFileAsync(RoomId,
                    fileAttachment == lastFile ? SendingMessage : string.Empty,
                    fileAttachment.File.FileName,
                    fileAttachment.File.FilePath,
                    chatSideBarViewModel.PrivateChatParticipantId,
                    replyToPreviewId,
                    roomCts.Token
               );
            }

            AttachedFiles.Clear();
            SendingMessage = string.Empty;
            replyToPreviewId = null;
            ReplyToPreview = null;
        }
        catch (Exception ex)
        {
            InAppNotifier.Error($"Не удалось отправить сообщение: {ex.Message}");
        }
    }

    /// <summary>
    /// Занять слот медленного режима после успешной отправки сообщения
    /// </summary>
    private void TryConsumeSlowMode()
    {
        var slowModeSeconds = room.Limits?.SlowModeSeconds ?? 0;
        if (slowModeSeconds <= 0)
        {
            return;
        }

        SlowModeRemaining = TimeSpan.FromSeconds(slowModeSeconds);
        slowModeTimer.Start();
    }

    /// <summary>
    /// Применить лимиты комнаты к локальному UI
    /// </summary>
    private void ApplyRoomLimits(RoomLimits? limits)
    {
        var effectiveLimits = limits ?? new RoomLimits();

        CallsAllowed = effectiveLimits.CallsAllowed;
        ScreenDemoAllowed = effectiveLimits.ScreenDemoAllowed;
        MaxMessageLength = effectiveLimits.MaxMessageLength > 0
            ? effectiveLimits.MaxMessageLength
            : DesktopConstants.MaximumAvailableTextMessageSize;
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task Reconnect()
    {
        if (IsConnecting)
        {
            reconnectRoomCts?.Cancel();
            IsConnecting = false;
            return;
        }

        IsConnecting = true;

        reconnectRoomCts = CancellationTokenSource.CreateLinkedTokenSource(roomCts.Token);

        var chosenAddress = chatSideBarViewModel.ChosenConnectAddress;

        if (chosenAddress != null && !chatSideBarViewModel.ConnectionAddresses.Contains(chosenAddress))
        {
            chosenAddress = null;
        }

        if (chosenAddress != null)
        {
            await ConnectUsingAsync(chosenAddress.Endpoint!, reconnectRoomCts);
        }
        else
        {
            foreach (var endpoint in room.ConnectionAddresses.ToList())
            {
                var connected = await ConnectUsingAsync(endpoint, reconnectRoomCts);

                if (connected || reconnectRoomCts.IsCancellationRequested)
                {
                    break;
                }
            }
        }

        IsConnecting = false;
        reconnectRoomCts = null;
    }

    /// <summary>
    /// Одна попытка подключения по адресу. True — прекращать перебор адресов
    /// </summary>
    private async Task<bool> ConnectUsingAsync(IEndpoint endpoint, CancellationTokenSource cts)
    {
        if (!await termsAcceptanceService.EnsureAcceptedAsync())
        {
            return false;
        }

        var reconnectResult = await roomConnectionUiService.JoinAsync(new RoomJoinArgs
        {
            Cts = cts,
            ExpectedRoomId = RoomId,
            Endpoint = endpoint,
            ShowLoadingDialog = false,
            OnRoomReady = async (readyRoom, readyConnectionId) =>
            {
                if (readyRoom == null)
                {
                    return;
                }

                await RefreshAfterReconnect(readyRoom, readyConnectionId);
            }
        }, cts.Token);

        if (reconnectResult.PasswordRejected)
        {
            var retry = await dialogService.ShowDialogAsync<RoomPasswordViewModel>();
            if (retry! == false)
            {
                return false;
            }

            reconnectResult = await roomConnectionUiService.JoinAsync(new RoomJoinArgs
            {
                Cts = cts,
                ExpectedRoomId = RoomId,
                Endpoint = endpoint,
                ShowLoadingDialog = false,
                Password = retry!.Password,
                OnRoomReady = async (readyRoom, readyConnectionId) =>
                {
                    if (readyRoom == null)
                    {
                        return;
                    }

                    await RefreshAfterReconnect(readyRoom, readyConnectionId);
                }
            }, cts.Token);
        }

        if (reconnectResult.Failure == null || reconnectResult.RoomIdentityMismatchException == null)
        {
            return reconnectResult.Failure == null;
        }

        switch (reconnectResult.RoomMismatchChoice)
        {
            case RoomMismatchChoice.JoinNew:
                await discoveryViewModel.OnRoomJoin(endpoint, reconnectResult.RoomIdentityMismatchException.ActualRoom.Id,
                    requiresPassword: reconnectResult.RoomIdentityMismatchException.ActualRoom.HasPassword);
                break;
            case RoomMismatchChoice.Replace:
                connectionId = reconnectResult.RoomIdentityMismatchException.ConnectionId;
                await Disconnect(asForget: true, navigateAway: false);
                await discoveryViewModel.OnRoomJoin(endpoint, reconnectResult.RoomIdentityMismatchException.ActualRoom.Id,
                    requiresPassword: reconnectResult.RoomIdentityMismatchException.ActualRoom.HasPassword);
                break;
            case RoomMismatchChoice.None:
            case RoomMismatchChoice.Cancel:
            case null:
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }

        return true;
    }

    private async Task RefreshAfterReconnect(Room updatedRoom, Guid connectionId)
    {
        chatSideBarViewModel.LoadRoomDataAndRefresh(room, localParticipant);

        room = updatedRoom;
        this.connectionId = connectionId;

        RoomName = room.Name;
        IsHost = localParticipant.Id == room.HostParticipant.Id;
        IsOnline = room.IsOnline;
        IsAvailableForNetwork = IsOnline || IsHost;

        if (!IsHost)
        {
            await RequestStateActionsAsync();
        }
        else
        {
            loadingTcs?.SetResult();
        }

        IsOnline = true;
        chatSideBarViewModel.IsOnline = true;
        IsConnecting = false;
        IsRehosting = false;

        InitializeConnectionActions();

        await ShowRoomRulesIfRequiredAsync();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task Rehost()
    {
        if (IsRehosting)
        {
            createRoomCts?.Cancel();
            return;
        }

        if (!await termsAcceptanceService.EnsureAcceptedAsync())
        {
            return;
        }

        IsRehosting = true;
        createRoomCts = CancellationTokenSource.CreateLinkedTokenSource(roomCts.Token);

        var hostResult = await roomConnectionUiService.HostAsync(new RoomHostArgs
        {
            RoomInfo = new RoomInfo(room),
            NetworkOptions = room.LocalRoomSettings.NetworkOptions,
            OnRoomReady = async room =>
            {
                await RefreshAfterReconnect(room, CoreRegistryConstants.LocalConnectionId);
                InAppNotifier.Success($"Комната {room.Name} успешно хоститься!");
            }
        }, createRoomCts.Token);

        if (hostResult.Failure != null)
        {
            await featureCollection.Core.Lifecycle.StopHostingAsync(RoomId);
            await featureCollection.Discovery.DiscoveryService.StopDiscoveryAsync(RoomId);
            InAppNotifier.Info(hostResult.ErrorMessage ?? "Не удалось захостить комнату");
        }

        createRoomCts = null;
        IsRehosting = false;
    }
}
