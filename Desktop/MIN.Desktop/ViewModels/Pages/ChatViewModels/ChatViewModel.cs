using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Collections;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Extensions;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Stores.Contracts.Constants;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Desktop.Contracts.Enums;
using MIN.Desktop.Contracts.Interfaces;
using MIN.Desktop.Infrastructure.Extensions;
using MIN.Desktop.Infrastructure.Services;
using MIN.Desktop.ViewModels.Base;
using MIN.Desktop.ViewModels.Cards.Messages;
using MIN.Desktop.ViewModels.Modals;
using MIN.Desktop.ViewModels.Windows;
using MIN.DI.FeatureCollection;

namespace MIN.Desktop.ViewModels.Pages.ChatViewModels;

/// <summary>
/// Модель чата
/// </summary>
public partial class ChatViewModel : ValidatingRoutableViewModelBase
{
    private readonly ChatSideBarViewModel chatSideBarViewModel;
    private readonly DiscoveryViewModel discoveryViewModel;
    private readonly MainSideBarViewModel mainSideBarViewModel;
    private readonly MainWindowViewModel mainWindowViewModel;
    private readonly ScreenDemoWindowsService screenDemoWindowsService;
    private readonly IDialogService dialogService;
    private readonly IMinFeatureCollection featureCollection;
    private readonly ITermsAcceptanceService termsAcceptanceService;
    private readonly IRoomConnectionUiService roomConnectionUiService;
    private readonly CancellationTokenSource roomCts = new();
    private readonly ParticipantInfo localParticipant = null!;

    private TaskCompletionSource? loadingTcs = new();
    private Guid connectionId;
    private bool isInitialized;
    private Room room = null!;

    /// <inheritdoc />
    public override ViewLayoutType LayoutType => ViewLayoutType.Central;

    /// <inheritdoc />
    public override EventHandler? OnNavigatedTo { get; }

    /// <inheritdoc />
    public override EventHandler? OnNavigatedFrom { get; }

    /// <summary>
    /// Идентификатор комнаты
    /// </summary>
    public Guid RoomId { get; private set; }

    /// <summary>
    /// Имя комнаты
    /// </summary>
    [ObservableProperty]
    public partial string RoomName { get; set; } = string.Empty;

    /// <summary>
    /// Является ли локальный пользователь хостом комнаты
    /// </summary>
    [ObservableProperty]
    public partial bool IsHost { get; set; }

    /// <summary>
    /// Подключены ли мы сейчас к комнате, или хостим
    /// </summary>
    [ObservableProperty]
    public partial bool IsOnline { get; set; }

    /// <summary>
    /// Можем ли мы воспользоваться функцией комнаты
    /// </summary>
    [ObservableProperty]
    public partial bool IsAvailableForNetwork { get; set; }

    /// <summary>
    /// Боковая панель чата
    /// </summary>
    public ChatSideBarViewModel SideBar => chatSideBarViewModel;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ChatViewModel"/>
    /// </summary>
    public ChatViewModel(ChatSideBarViewModel chatSideBarViewModel,
        MainSideBarViewModel mainSideBarViewModel,
        DiscoveryViewModel discoveryViewModel,
        MainWindowViewModel mainWindowViewModel,
        ScreenDemoWindowsService screenDemoWindowsService,
        IMinFeatureCollection featureCollection,
        IRoomConnectionUiService roomConnectionUiService,
        ITermsAcceptanceService termsAcceptanceService,
        IDialogService dialogService)
    {
        this.featureCollection = featureCollection;
        this.roomConnectionUiService = roomConnectionUiService;
        this.mainSideBarViewModel = mainSideBarViewModel;
        this.discoveryViewModel = discoveryViewModel;
        this.mainWindowViewModel = mainWindowViewModel;
        this.screenDemoWindowsService = screenDemoWindowsService;
        this.chatSideBarViewModel = chatSideBarViewModel;
        this.termsAcceptanceService = termsAcceptanceService;
        this.dialogService = dialogService;

        #if MIN_WINDOWS
        CanShareScreen = true;
        #else
        CanShareScreen = false;
        #endif

        if (Design.IsDesignMode)
        {
            return;
        }

        localParticipant = featureCollection.Core.IdentityService.SelfParticipant.ToParticipantInfo();

        OnNavigatedTo = ActionOnNavigatedTo;
        OnNavigatedFrom = ActionOnNavigatedFrom;

        InitializeUiActions();
    }

    private void InitializeUiActions()
    {
        InitializeLayoutStyles();
        InitializeTimers();
        InitializeObservableCollections();
    }

    private async void ActionOnNavigatedTo(object? sender, EventArgs e)
    {
        if (chatSideBarViewModel.IsOpened)
        {
            ChangeView(chatSideBarViewModel);
        }

        var previousCards = Messages.ToList();

        hasScrolledHistory = false;
        renderedMessageCount = 0;
        maxRenderedMessages = StoreConstants.MessagesPageSize;
        oldestLoadedTimestamp = null;
        oldestLoadedMessageId = null;
        canLoadOlderMessages = false;
        isLoadingOlderHistory = false;
        lastChatMessage = null;
        lastPrivateChatParticipantId = null;

        var context = featureCollection.Core.RoomFactory.GetOrCreateContext(RoomId);
        var lastHistory = context.Messages.GetRecentHistory().ToList();
        var cards = await RenderMessagesToBufferAsync(lastHistory, appendOnTop: false);

        Messages = new AvaloniaList<BaseChatMessageViewModel>(cards);

        foreach (var card in previousCards)
        {
            card.Dispose();
        }

        if (lastHistory.Count > 0)
        {
            var oldest = lastHistory[0];
            oldestLoadedTimestamp = oldest.Timestamp;
            oldestLoadedMessageId = oldest.Id;
        }

        var moreExists = context.Messages
            .GetMessagesOlderThan(oldestLoadedTimestamp, oldestLoadedMessageId, 1)
            .Any();

        if (moreExists || context.Messages.GetMessageCount() < room.TotalMessageCount)
        {
            canLoadOlderMessages = true;
        }

        await ScrollToBottomAsync();
    }

    private void ActionOnNavigatedFrom(object? sender, EventArgs e)
    {
        if (!hasScrolledHistory)
        {
            return;
        }

        DisposeMessageCards();
        Messages.ClearAndDispose();
        renderedMessageCount = 0;
        canLoadOlderMessages = false;
        isLoadingOlderHistory = false;
    }

    /// <inheritdoc />
    public override async Task ViewContentLoadAsync(CancellationToken cancellationToken)
    {
        if (loadingTcs != null)
        {
            await loadingTcs.Task;
            await UpdateChatFlow();
        }
    }

    partial void OnIsOnlineChanged(bool value)
    {
        IsAvailableForNetwork = value || IsHost;
    }

    partial void OnIsAvailableForNetworkChanged(bool value)
    {
        foreach (var message in Messages)
        {
            message.IsAvailableForNetwork = value;
        }
    }

    /// <summary>
    /// Использовать активное подключение для уже инициализированной комнате (восстановленной из файла или открытой ранее).
    /// </summary>
    public async Task AdoptLiveRoom(Room updatedRoom, Guid connectionId)
        => await RefreshAfterReconnect(updatedRoom, connectionId);

    /// <summary>
    /// Подгрузить данные о комнате и перезагрузить страницу
    /// </summary>
    public async Task LoadRoomDataAndRefresh(Room room, Guid connectionId)
    {
        if (isInitialized)
        {
            return;
        }

        isInitialized = true;

        ToggleRightSideBar();
        chatSideBarViewModel.LoadRoomDataAndRefresh(room, localParticipant);

        this.room = room;
        this.connectionId = connectionId;

        RoomName = room.Name;
        IsHost = localParticipant.Id == room.HostParticipant.Id;
        IsOnline = room.IsOnline;
        chatSideBarViewModel.IsOnline = IsOnline;
        IsAvailableForNetwork = IsOnline || IsHost;
        RoomId = room.Id;

        ApplyRoomLimits(room.Limits);
        SubscribeToEvents(featureCollection.Core.EventBus);

        if (!IsHost && room.IsOnline)
        {
            await RequestStateActionsAsync();
        }
        else
        {
            loadingTcs?.SetResult();
            loadingTcs = null;
        }

        InitializeConnectionActions();
    }

    private void InitializeConnectionActions()
    {
        InitializeNotifications();
        InitializeDemoWindows();
        InitializeParentFormWindowStateEvents();
    }

    private async Task CleanUpServicesAsync(bool asForget)
    {
        if (IsHost)
        {
            await featureCollection.Discovery.DiscoveryService.StopDiscoveryAsync(RoomId);
            if (asForget)
            {
                await featureCollection.Core.Lifecycle.ForgetHostingAsync(RoomId);
            }
            else
            {
                await featureCollection.Core.Lifecycle.StopHostingAsync(RoomId);
            }
        }
        else
        {
            if (asForget)
            {
                await featureCollection.Core.Lifecycle.ForgetRoomAsync(RoomId, connectionId);
            }
            else
            {
                await featureCollection.Core.Lifecycle.DisconnectAsync(RoomId, connectionId);
            }
        }
    }

    private async Task Disconnect(bool asForget, bool navigateAway = true)
    {
        ClearTypingStatus();

        if (asForget)
        {
            await DisposeAsync();
        }

        await CleanUpServicesAsync(asForget);

        if (asForget && navigateAway)
        {
            ChangeView(discoveryViewModel);
        }
    }

    /// <inheritdoc cref="IAsyncDisposable.DisposeAsync"/>
    public async ValueTask DisposeAsync()
    {
        DisableAllConnectionActions();
        roomScope.Dispose();
        errorToken.Dispose();
        await roomCts.CancelAsync();
        typingTimer.Dispose();
        roomCts.Dispose();
    }
}
