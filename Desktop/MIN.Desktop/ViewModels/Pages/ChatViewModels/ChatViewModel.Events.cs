using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using MIN.Chat.Events;
using MIN.Common.Core.Contracts.Interfaces;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Events;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Messaging.RoomRelated;
using MIN.Core.Stores.Contracts.Constants;
using MIN.Desktop.Contracts.Models.Statuses;
using MIN.Desktop.Infrastructure.Events;
using MIN.Desktop.Infrastructure.Services;
using MIN.Desktop.Infrastructure.Extensions;
using MIN.Desktop.ViewModels.Cards;
using MIN.FileTransfer.Events;
using MIN.FileTransfer.Services.Contracts.Models.Enums;
using MIN.ScreenDemo.Events;
using MIN.Sessions.Core.Events;
using MIN.Voice.Events;

namespace MIN.Desktop.ViewModels.Pages.ChatViewModels;

/// <summary>
/// Модель чата
/// </summary>
public partial class ChatViewModel
{
    private IEventScope roomScope = null!;
    private IDisposable errorToken = null!;

    private void SubscribeToEvents(IEventBus eventBus)
    {
        roomScope = eventBus.CreateScope(RoomId);

        // Text
        roomScope.Subscribe<ChatTextMessageReceivedEvent>(OnChatTextMessageReceived);

        // Files
        roomScope.Subscribe<FileMetaDataMessageReceivedEvent>(OnFileMetaDataMessageReceived);
        roomScope.Subscribe<FileTransferStartedEvent>(OnFileTransferStarted);
        roomScope.Subscribe<FileTransferCompletedEvent>(OnFileTransferCompleted);
        roomScope.Subscribe<FileTransferFailedEvent>(OnFileTransferFailed);

        // Sessions
        roomScope.Subscribe<SessionReadyMessageReceivedEvent>(OnSessionReadyMessageReceived);

        // Voice calls
        roomScope.Subscribe<VoiceCallStartedEvent>(OnVoiceCallStarted);
        roomScope.Subscribe<VoiceCallEndedEvent>(OnVoiceCallEnded);
        roomScope.Subscribe<VoiceParticipantJoinedEvent>(OnVoiceParticipantJoined);
        roomScope.Subscribe<VoiceParticipantLeftEvent>(OnVoiceParticipantLeft);
        roomScope.Subscribe<VoiceCallStateReceivedEvent>(VoiceCallStateReceived);

        // Screen demo
        roomScope.Subscribe<ScreenDemoStartedEvent>(OnScreenDemoStarted);
        roomScope.Subscribe<ScreenDemoEndedEvent>(OnScreenDemoEnded);
        roomScope.Subscribe<ScreenDemoEstablishedEvent>(OnScreenDemoEstablished);
        roomScope.Subscribe<ScreenDemoViewerLeftEvent>(OnScreenDemoViewerLeft);
        roomScope.Subscribe<ScreenDemoStateReceivedEvent>(OnScreenDemoStateReceived);

        // Other
        roomScope.Subscribe<RoomInfoUpdatedMessageEvent>(OnRoomInfoUpdated);
        roomScope.Subscribe<ChatHistoryUpdatedEvent>(OnChatHistoryUpdated);
        roomScope.Subscribe<ChatHistoryClearedEvent>(OnChatHistoryCleared);
        roomScope.Subscribe<RoomSyncedEvent>(OnRoomSyncedEvent);

        roomScope.Subscribe<MessageDeletedEvent>(ChatMessageDeleted);
        roomScope.Subscribe<MessageUpdatedEvent>(ChatMessageEdited);
        roomScope.Subscribe<OnlineStatusChangedEvent>(OnOnlineStatusChanged);

        roomScope.Subscribe<PingMeasuredEvent>(OnPingMeasured);
        roomScope.Subscribe<ParticipantJoinedEvent>(OnParticipantJoined);
        roomScope.Subscribe<ParticipantLeftEvent>(OnParticipantLeft);
        roomScope.Subscribe<RoomWentOfflineEvent>(OnRoomWentOffline);

        errorToken = eventBus.Subscribe<ErrorOccurredEvent>(OnErrorOccured);
    }

    private async Task PublishNewDescribable(Guid id, IDescribable describable, CancellationToken cancellationToken)
        => await featureCollection.Core.EventBus.PublishAsync(new DescribableMessageReceivedEvent()
        {
            RoomId = RoomId,
            MessageId = id,
            DescribableMessage = describable
        }, cancellationToken);

    private async Task AddToChatFlowAndNotify<T>(T message, CancellationToken cancellationToken) where T : class, IMessage, IDescribable
    {
        await AddMessageToChatFlow(message);
        await PublishNewDescribable(message.Id, message, cancellationToken);
        NotifyIfNeeded(message);
    }

    private async Task OnChatTextMessageReceived(ChatTextMessageReceivedEvent eventMessage, CancellationToken cancellationToken)
        => await AddToChatFlowAndNotify(eventMessage.Message, cancellationToken);

    private async Task OnSessionReadyMessageReceived(SessionReadyMessageReceivedEvent eventMessage, CancellationToken cancellationToken)
        => await AddToChatFlowAndNotify(eventMessage.Message, cancellationToken);

    #region Voice chat related

    private Task OnVoiceCallStarted(VoiceCallStartedEvent eventMessage, CancellationToken cancellationToken)
    {
        Dispatcher.UIThread.Post(async void () =>
        {
            IsVoiceChatActive = true;
            CallDuration = TimeSpan.Zero;
            callStartedAt = DateTime.Now;
            callTimer.Start();
            activeVoiceChatSubroomId = eventMessage.Message.SubRoomId;
            IsInVoiceChat = eventMessage.Participant.Id == localParticipant.Id;
            AddToVoiceChatParticipant(eventMessage.Participant);
            await AddToChatFlowAndNotify(eventMessage.Message, cancellationToken);
        });
        return Task.CompletedTask;
    }

    private Task OnVoiceCallEnded(VoiceCallEndedEvent eventMessage, CancellationToken cancellationToken)
    {
        Dispatcher.UIThread.Post(() =>
        {
            VoiceChatParticipants.Clear();
            IsMuted = false;
            callTimer.Stop();
            activeVoiceChatSubroomId = null;
            IsInVoiceChat = false;
            IsVoiceChatActive = false;
            IsSharingScreen = false;
            UpdateActiveStream();
        });
        return Task.CompletedTask;
    }

    private Task VoiceCallStateReceived(VoiceCallStateReceivedEvent eventMessage, CancellationToken cancellationToken)
    {
        Dispatcher.UIThread.Post(() =>
        {
            VoiceChatParticipants.Clear();
            callStartedAt = eventMessage.StartedAt;
            IsVoiceChatActive = eventMessage.ActiveSubRoomId != null;

            if (IsVoiceChatActive)
            {
                callTimer.Start();
            }

            activeVoiceChatSubroomId = eventMessage.ActiveSubRoomId;
            foreach (var participant in eventMessage.CallParticipants)
            {
                AddToVoiceChatParticipant(participant);
            }

            loadingTcs?.SetResult();
            loadingTcs = null;

            UpdateActiveStream();
        });

        return Task.CompletedTask;
    }

    private Task OnVoiceParticipantJoined(VoiceParticipantJoinedEvent eventMessage, CancellationToken cancellationToken)
    {
        if (eventMessage.Participant.Id == localParticipant.Id)
        {
            IsInVoiceChat = true;
        }
        AddToVoiceChatParticipant(eventMessage.Participant);
        return Task.CompletedTask;
    }

    private Task OnVoiceParticipantLeft(VoiceParticipantLeftEvent eventMessage, CancellationToken cancellationToken)
    {
        if (eventMessage.Participant.Id == localParticipant.Id)
        {
            IsMuted = false;
            IsInVoiceChat = false;
        }
        var voiceParticipant = VoiceChatParticipants.FirstOrDefault(x => x.ParticipantId == eventMessage.Participant.Id);
        if (voiceParticipant != null)
        {
            VoiceChatParticipants.Remove(voiceParticipant);
            voiceParticipant.Dispose();
        }
        return Task.CompletedTask;
    }

    private void AddToVoiceChatParticipant(Participant participant)
    {
        var card = new ParticipantVoiceCardViewModel(participant, roomScope,
            localParticipant.Id == participant.Id);
        card.OnForceMuted += (forceMuted) =>
        {
            if (forceMuted)
            {
                OnUnmuteParticipantRequested(participant.Id);
            }
            else
            {
                OnMuteParticipantRequested(participant.Id);
            }
        };
        card.OnParticipantDesiredVolumeChanged += (volume) =>
        {
            OnNewDesiredVolumeRequested(participant.Id, volume);
        };
        VoiceChatParticipants.Add(card);
    }

    #endregion

    #region Screen demo related

    private Task OnScreenDemoStarted(ScreenDemoStartedEvent eventMessage, CancellationToken cancellationToken)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (eventMessage.SharerId == localParticipant.Id)
            {
                IsSharingScreen = true;
            }

            MoveStreamingParticipantFirst(eventMessage.SharerId);
            UpdateActiveStream();
        });
        return Task.CompletedTask;
    }

    private Task OnScreenDemoEnded(ScreenDemoEndedEvent eventMessage, CancellationToken cancellationToken)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (eventMessage.SharerId == localParticipant.Id)
            {
                IsSharingScreen = false;
            }

            UpdateActiveStream();
        });
        return Task.CompletedTask;
    }

    private Task OnScreenDemoEstablished(ScreenDemoEstablishedEvent eventMessage, CancellationToken cancellationToken)
    {
        UpdateActiveStream();
        return Task.CompletedTask;
    }

    private Task OnScreenDemoViewerLeft(ScreenDemoViewerLeftEvent eventMessage, CancellationToken cancellationToken)
    {
        UpdateActiveStream();
        return Task.CompletedTask;
    }

    private Task OnScreenDemoStateReceived(ScreenDemoStateReceivedEvent eventMessage, CancellationToken cancellationToken)
    {
        loadingTcs?.SetResult();
        loadingTcs = null;
        UpdateActiveStream();
        return Task.CompletedTask;
    }

    #endregion

    #region File related

    private async Task OnFileMetaDataMessageReceived(FileMetaDataMessageReceivedEvent eventMessage, CancellationToken cancellationToken)
        => await AddToChatFlowAndNotify(eventMessage.Message, cancellationToken);

    private Task OnFileTransferStarted(FileTransferStartedEvent eventMessage, CancellationToken cancellationToken)
    {
        if (eventMessage.Direction != FileTransferDirection.Upload || !IsHost)
        {
            return Task.CompletedTask;
        }

        var sanitizedSize = featureCollection.FileTransfer.FileHelperService.FormatFileSize(eventMessage.FileSize);
        AddStatus(new FileUploadingStatus(eventMessage.FileMetadataId, eventMessage.FileName, eventMessage.Sender.Name, sanitizedSize));
        return Task.CompletedTask;
    }

    private Task OnFileTransferCompleted(FileTransferCompletedEvent eventMessage, CancellationToken cancellationToken)
    {
        RemoveStatus(eventMessage.FileMetadataId);
        return Task.CompletedTask;
    }


    private Task OnFileTransferFailed(FileTransferFailedEvent eventMessage, CancellationToken cancellationToken)
    {
        RemoveStatus(eventMessage.FileMetadataId);
        return Task.CompletedTask;
    }

    #endregion

    #region Participant related

    private async Task OnParticipantJoined(ParticipantJoinedEvent eventMessage, CancellationToken cancellationToken)
    {
        if (!eventMessage.IsRejoin)
        {
            await AddToChatFlowAndNotify(eventMessage.Message, cancellationToken);
        }
        chatSideBarViewModel.UpdateParticipantFlow(room.CurrentParticipants);
    }

    private async Task OnParticipantLeft(ParticipantLeftEvent eventMessage, CancellationToken cancellationToken)
    {
        var leavingParticipantId = eventMessage.Message.Participant.Id;
        if (chatSideBarViewModel.PrivateChatParticipantId == leavingParticipantId)
        {
            chatSideBarViewModel.PrivateChatParticipantId = null;
        }

        if (eventMessage.Message.IsLeftRoom)
        {
            await AddToChatFlowAndNotify(eventMessage.Message, cancellationToken);
        }

        RemoveTypingParticipant(eventMessage.Message.Participant);
        chatSideBarViewModel.UpdateParticipantFlow(room.CurrentParticipants);
    }

    #endregion

    #region Room related

    private async Task OnRoomInfoUpdated(RoomInfoUpdatedMessageEvent eventMessage, CancellationToken ct)
    {
        if (RoomName != eventMessage.RoomInfo.Name)
        {
            await SendSystemMessage(new SystemTextMessage
            {
                Content = $"Хост поменял название комнаты с {RoomName} на {eventMessage.RoomInfo.Name}",
            }, needsToNotify: true);
            RoomName = eventMessage.RoomInfo.Name;
        }

        ApplyRoomLimits(eventMessage.RoomInfo.Limits);

        chatSideBarViewModel.UpdateStats(room);

        room.Rules = eventMessage.RoomInfo.Rules;
        await ShowRoomRulesIfRequiredAsync();
    }

    private Task OnChatHistoryUpdated(ChatHistoryUpdatedEvent eventMessage, CancellationToken cancellationToken)
    {
        Dispatcher.UIThread.Post(async void () =>
        {
            var e = eventMessage.Message;

            room.TotalMessageCount = e.TotalCount;
            hasScrolledHistory = true;
            canLoadOlderMessages = false;
            maxRenderedMessages += StoreConstants.MessagesPageSize;

            await RenderMessagesOnTop(e.Messages);

            if (e.Messages.Count > 0)
            {
                var oldest = e.Messages[^1];
                oldestLoadedTimestamp = oldest.Timestamp;
                oldestLoadedMessageId = oldest.Id;
            }

            var context = featureCollection.Core.RoomFactory.GetOrCreateContext(RoomId);
            var moreInMemory = context.Messages
                .GetMessagesOlderThan(oldestLoadedTimestamp, oldestLoadedMessageId, 1)
                .Any();

            if (moreInMemory || context.Messages.GetMessageCount() < room.TotalMessageCount)
            {
                canLoadOlderMessages = true;
            }
        });

        return Task.CompletedTask;
    }

    private async Task OnChatHistoryCleared(ChatHistoryClearedEvent eventMessage, CancellationToken cancellationToken)
    {
        canLoadOlderMessages = false;
        isLoadingOlderHistory = false;
        DisposeMessageCards();
        Messages.ClearAndDispose();
        renderedMessageCount = 0;
        MissedMessagesCount = 0;
        maxRenderedMessages = StoreConstants.MessagesPageSize;
        oldestLoadedTimestamp = null;
        oldestLoadedMessageId = null;
        hasScrolledHistory = false;
        seenMessageIds.Clear();

        await SendSystemMessage(new SystemTextMessage()
        {
            Content = (eventMessage.Message as IDescribable).GetDescription()
        }, countTowardCap: true);
    }

    private async Task OnRoomSyncedEvent(RoomSyncedEvent eventMessage, CancellationToken cancellationToken)
    {
        foreach (var message in eventMessage.MissedMessages)
        {
            await AddMessageToChatFlow(message);
        }
    }

    private Task ChatMessageDeleted(MessageDeletedEvent eventMessage, CancellationToken cancellationToken)
    {
        RemoveMessage(eventMessage.MessageId);
        return Task.CompletedTask;
    }

    private Task ChatMessageEdited(MessageUpdatedEvent eventMessage, CancellationToken cancellationToken)
    {
        UpdateMessage(eventMessage.MessageId, eventMessage.NewMessage);
        return Task.CompletedTask;
    }

    private Task OnOnlineStatusChanged(OnlineStatusChangedEvent eventMessage, CancellationToken cancellationToken)
    {
        chatSideBarViewModel.UpdateParticipantsInfo();

        if (eventMessage.Status == OnlineStatus.Online)
        {
            chatSideBarViewModel.ResortOnlineParticipants();
        }

        if (eventMessage.Status == OnlineStatus.Typing)
        {
            AddTypingParticipant(eventMessage.Participant);
        }
        else
        {
            RemoveTypingParticipant(eventMessage.Participant);
        }

        return Task.CompletedTask;
    }

    private Task OnPingMeasured(PingMeasuredEvent eventMessage, CancellationToken cancellationToken)
    {
        chatSideBarViewModel.UpdatePing(eventMessage.PingMs);
        return Task.CompletedTask;
    }

    private Task OnRoomWentOffline(RoomWentOfflineEvent eventMessage, CancellationToken cancellationToken)
    {
        Dispatcher.UIThread.Post(() =>
        {
            var wasOnline = IsOnline;
            IsOnline = false;
            chatSideBarViewModel.IsOnline = false;
            DisableAllConnectionActions();
            if (string.IsNullOrEmpty(eventMessage.Reason) || !wasOnline)
            {
                return;
            }

            NotifyIfNeeded(eventMessage.Reason);
            InAppNotifier.Info(eventMessage.Reason);
        });
        return Task.CompletedTask;
    }

    #endregion

    private async Task OnErrorOccured(ErrorOccurredEvent e, CancellationToken cancellationToken)
    {
        if (e.NeedToDisconnect && e.RoomId == RoomId)
        {
            IsOnline = false;
            chatSideBarViewModel.IsOnline = false;
            DisableAllConnectionActions();
            if (!string.IsNullOrEmpty(e.ErrorMessage))
            {
                NotifyIfNeeded(e.ErrorMessage);
            }
            await Disconnect(e.NeedToDestroy);
        }
    }
}
