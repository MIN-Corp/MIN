using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Interfaces;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Transport.Contracts.Interfaces;

namespace MIN.Core.Entities;

/// <summary>
/// Комната
/// </summary>
public class Room : IRoomData
{
    /// <inheritdoc />
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <inheritdoc />
    public string Name { get; set; } = string.Empty;

    /// <inheritdoc />
    public int MaximumParticipants { get; set; }

    /// <inheritdoc />
    public int ParticipantCount => CurrentParticipants.Count;

    /// <inheritdoc />
    public int OnlineParticipantsCount => CurrentParticipants
        .Count(x => x.CurrentStatus is OnlineStatus.Online or OnlineStatus.Typing);

    /// <inheritdoc />
    public int TotalMessageCount { get; set; }

    /// <inheritdoc />
    public bool IsOnline { get; set; } = true;

    /// <inheritdoc />
    public DateTime CreatedAt { get; set; }

    /// <inheritdoc />
    public bool HasPassword { get; set; }

    /// <inheritdoc />
    public RoomLimits? Limits { get; set; } = new();

    /// <inheritdoc />
    public string? Rules { get; set; }

    /// <summary>
    /// Список адресов для подключения
    /// </summary>
    public IEnumerable<IEndpoint> ConnectionAddresses { get; set; } = [];

    /// <summary>
    /// Локальные настройки комнаты
    /// </summary>
    /// <remarks>
    /// Для новых участников всегда будет пустым
    /// </remarks>
    public LocalRoomSettings LocalRoomSettings { get; set; } = new();

    /// <summary>
    /// Хост комнаты
    /// </summary>
    public ParticipantInfo HostParticipant { get; init; } = null!;

    /// <summary>
    /// Текущие участников комнаты
    /// </summary>
    /// <remarks>
    /// Является лишь отображением из ParticipantStore
    /// </remarks>
    public List<Participant> CurrentParticipants { get; set; } = [];

    /// <summary>
    /// История чата
    /// </summary>
    /// <remarks>
    /// Является лишь отображением из MessageStore
    /// </remarks>
    public List<IMessage> ChatHistory { get; set; } = [];

    /// <summary>
    /// Заполнена ли комната (0 в лимите — без лимита)
    /// </summary>
    public bool IsFull => MaximumParticipants > 0 && CurrentParticipants.Count >= MaximumParticipants;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="Room"/>
    /// </summary>
    /// <remarks>
    /// Нужен для сериализации
    /// </remarks>
    public Room() { }

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="Room"/>
    /// </summary>
    public Room(IRoomData roomData)
    {
        Id = roomData.Id;
        Name = roomData.Name;
        HostParticipant = roomData.HostParticipant;
        MaximumParticipants = roomData.MaximumParticipants;
        IsOnline = roomData.IsOnline;
        CreatedAt = roomData.CreatedAt;
        HasPassword = roomData.HasPassword;
        Limits = roomData.Limits is null ? null : roomData.Limits with { };
        Rules = roomData.Rules;
    }

    /// <summary>
    /// Создать клон комнаты
    /// </summary>
    public Room Clone() => new()
    {
        Id = Id,
        Name = Name,
        MaximumParticipants = MaximumParticipants,
        IsOnline = IsOnline,
        CreatedAt = CreatedAt,
        HasPassword = HasPassword,
        HostParticipant = HostParticipant,
        CurrentParticipants = CurrentParticipants.ToList(),
        ChatHistory = ChatHistory.ToList(),
        TotalMessageCount = TotalMessageCount,
        ConnectionAddresses = ConnectionAddresses.ToList(),
        LocalRoomSettings = LocalRoomSettings with { },
        Limits = Limits is null ? null : Limits with { },
        Rules = Rules,
    };
}
