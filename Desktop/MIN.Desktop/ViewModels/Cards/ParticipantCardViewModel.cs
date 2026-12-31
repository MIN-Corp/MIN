using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MIN.Chat.Events;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Events;
using MIN.Desktop.ViewModels.Base;

namespace MIN.Desktop.ViewModels.Cards;

/// <summary>
/// Модель карточки участника на боковой панели
/// </summary>
public partial class ParticipantCardViewModel : CardViewModelBase
{
    private readonly Participant participant;
    private readonly bool isSelf;
    private readonly bool asHost;
    private IEventScope roomScope = null!;

    /// <summary>
    /// Идентификатор участника на карточке
    /// </summary>
    public Guid ParticipantId => participant.Id;

    /// <summary>
    /// Имя участника
    /// </summary>
    [ObservableProperty]
    public partial string ParticipantName { get; set; } = string.Empty;

    /// <summary>
    /// Статус участника
    /// </summary>
    [ObservableProperty]
    public partial OnlineStatus ParticipantStatus { get; set; }

    /// <summary>
    /// Время последнего онлайн
    /// </summary>
    [ObservableProperty]
    public partial DateTime ParticipantLastSeenAt { get; set; }

    /// <summary>
    /// Выбрана ли карточка в качестве приватного собеседника
    /// </summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>
    /// Является ли сейчас пользователь не в сети
    /// </summary>
    [ObservableProperty]
    public partial bool IsOffline { get; set; }

    /// <summary>
    /// Является ли пользователь хостом
    /// </summary>
    [ObservableProperty]
    public partial bool IsHost { get; set; }

    /// <summary>
    /// Может ли кикнуть участника
    /// </summary>
    [ObservableProperty]
    public partial bool CanKick { get; set; }

    /// <summary>
    /// Может ли приватно общаться
    /// </summary>
    [ObservableProperty]
    public partial bool CanStartPrivateChat { get; set; }

    /// <summary>
    /// Может ли вообще что-то делать
    /// </summary>
    [ObservableProperty]
    public partial bool CanInteract { get; set; }

    /// <summary>
    /// Является ли участник администратором
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanGrantAdmin), nameof(CanRevokeAdmin))]
    public partial bool IsAdmin { get; set; }

    /// <summary>
    /// Можно ли выдать администратора этому участнику
    /// </summary>
    public bool CanGrantAdmin => asHost && !IsHost && !IsAdmin;

    /// <summary>
    /// Можно ли отозвать администратора у этого участника
    /// </summary>
    public bool CanRevokeAdmin => asHost && !IsHost && IsAdmin;

    /// <summary>
    /// Доступно ли меню команд хоста (карточка хоста, текущий пользователь - администратор)
    /// </summary>
    [ObservableProperty]
    public partial bool CanRunCommands { get; set; }

    /// <summary>
    /// Событие по нажатию на кнопку начала приватного общения у участника
    /// </summary>
    public Action<bool, Participant>? OnPrivateChatMenuStripClicked { get; set; }

    /// <summary>
    /// Событие по нажатию на кнопку кика участника
    /// </summary>
    public Action<Participant>? OnKickParticipantClicked { get; set; }

    /// <summary>
    /// Событие по нажатию на кнопку бана участника
    /// </summary>
    public Action<Participant>? OnBanParticipantClicked { get; set; }

    /// <summary>
    /// Событие по нажатию на кнопку открытия консоли команд хоста
    /// </summary>
    public Action<Participant>? OnRunCommandsClicked { get; set; }

    /// <summary>
    /// Событие по нажатию на кнопку выдачи админ-прав
    /// </summary>
    public Action<Participant>? OnGrantAdminClicked { get; set; }

    /// <summary>
    /// Событие по нажатию на кнопку отзыва админ-прав
    /// </summary>
    public Action<Participant>? OnRevokeAdminClicked { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ParticipantCardViewModel"/>
    /// </summary>
    public ParticipantCardViewModel(Participant participant,
        IEventBus eventBus,
        Guid roomId,
        bool isHost,
        bool isSelf,
        bool asHost)
    {
        this.participant = participant;
        this.isSelf = isSelf;
        this.asHost = asHost;
        CanKick = asHost && !isSelf;
        IsHost = isHost;
        CanStartPrivateChat = !isSelf;
        CanInteract = CanKick || CanStartPrivateChat;
        IsAdmin = participant.Role == ParticipantRole.Admin;

        if (Design.IsDesignMode)
        {
            return;
        }

        FillLabels();
        SubscribeToEvents(eventBus, roomId);
    }

    private void SubscribeToEvents(IEventBus eventBus, Guid roomId)
    {
        roomScope = eventBus.CreateScope(roomId);
        if (!isSelf)
        {
            roomScope.Subscribe<OnlineStatusChangedEvent>(OnOnlineStatusChanged);
        }
        roomScope.Subscribe<ParticipantUpdatedEvent>(OnParticipantUpdated);
    }

    private Task OnOnlineStatusChanged(OnlineStatusChangedEvent eventMessage, CancellationToken cancellationToken)
    {
        if (eventMessage.Participant.Id != participant.Id)
        {
            return Task.CompletedTask;
        }

        ParticipantStatus = isSelf ? OnlineStatus.Online : eventMessage.Status;
        IsOffline = ParticipantStatus == OnlineStatus.Offline;
        if (eventMessage.Status == OnlineStatus.Offline)
        {
            ParticipantLastSeenAt = DateTime.Now;
        }
        return Task.CompletedTask;
    }

    private Task OnParticipantUpdated(ParticipantUpdatedEvent eventMessage, CancellationToken cancellationToken)
    {
        if (eventMessage.NewParticipant.Id != participant.Id)
        {
            return Task.CompletedTask;
        }

        ParticipantName = eventMessage.NewParticipant.Name;
        IsAdmin = eventMessage.NewParticipant.Role == ParticipantRole.Admin;
        return Task.CompletedTask;
    }

    /// <summary>
    /// Пометить как офлайн (себя не помечает)
    /// </summary>
    public void MarkAsOffline()
    {
        if (IsOffline)
        {
            return;
        }

        ParticipantStatus = isSelf ? OnlineStatus.Online : OnlineStatus.Offline;
        IsOffline = ParticipantStatus == OnlineStatus.Offline;
        ParticipantLastSeenAt = DateTime.Now;
    }

    [RelayCommand]

    private void TogglePrivateChat()
    {
        IsSelected = !IsSelected;
        OnPrivateChatMenuStripClicked?.Invoke(IsSelected, participant);
    }

    [RelayCommand]
    private void KickParticipant() => OnKickParticipantClicked?.Invoke(participant);

    [RelayCommand]
    private void BanParticipant() => OnBanParticipantClicked?.Invoke(participant);

    /// <summary>
    /// Обновить доступность меню команд хоста (когда текущий пользователь админ/не админ)
    /// </summary>
    public void SetSelfIsAdmin(bool selfIsAdmin)
        => CanRunCommands = IsHost && selfIsAdmin;

    /// <summary>
    /// Обновить роль участника на карточке (вызывается на хосте при смене роли)
    /// </summary>
    public void SetAdminRole(ParticipantRole role)
        => IsAdmin = role == ParticipantRole.Admin;

    [RelayCommand]
    private void RunCommands() => OnRunCommandsClicked?.Invoke(participant);

    [RelayCommand]
    private void GrantAdmin() => OnGrantAdminClicked?.Invoke(participant);

    [RelayCommand]
    private void RevokeAdmin() => OnRevokeAdminClicked?.Invoke(participant);

    private void FillLabels()
    {
        ParticipantName = participant.Name;
        ParticipantStatus = isSelf ? OnlineStatus.Online : participant.CurrentStatus;
        IsOffline = ParticipantStatus == OnlineStatus.Offline;
        ParticipantLastSeenAt = participant.LastSeenOnline;
    }

    /// <inheritdoc cref="IDisposable.Dispose"/>
    public override void Dispose()
    {
        roomScope.Dispose();
        base.Dispose();
    }
}
