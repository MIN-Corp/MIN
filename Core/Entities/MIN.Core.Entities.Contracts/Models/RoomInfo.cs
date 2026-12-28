using MIN.Core.Entities.Contracts.Interfaces;

namespace MIN.Core.Entities.Contracts.Models;

/// <summary>
/// Данные комнаты для передачи по сети
/// </summary>
public record RoomInfo : IRoomData
{
    /// <inheritdoc />
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <inheritdoc />
    public string Name { get; set; } = string.Empty;

    /// <inheritdoc />
    public int ParticipantCount { get; set; }

    /// <inheritdoc />
    public int TotalMessageCount { get; init; }

    /// <inheritdoc />
    public int MaximumParticipants { get; set; }

    /// <inheritdoc />
    public int OnlineParticipantsCount { get; set; }

    /// <summary>
    /// Есть ли лимит участников (0 означает отсутствие лимита)
    /// </summary>
    public bool HasParticipantsLimit => MaximumParticipants > 0;

    /// <inheritdoc />
    public bool IsOnline { get; init; } = true;

    /// <inheritdoc />
    public ParticipantInfo HostParticipant { get; set; } = null!;

    /// <inheritdoc />
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <inheritdoc />
    public bool HasPassword { get; set; }

    /// <inheritdoc />
    public RoomLimits? Limits { get; set; } = new();

    /// <inheritdoc />
    public string? Rules { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="RoomInfo"/>
    /// </summary>
    public RoomInfo(IRoomData room)
    {
        Id = room.Id;
        Name = room.Name;
        HostParticipant = room.HostParticipant;
        ParticipantCount = room.ParticipantCount;
        OnlineParticipantsCount = room.OnlineParticipantsCount;
        TotalMessageCount = room.TotalMessageCount;
        MaximumParticipants = room.MaximumParticipants;
        IsOnline = room.IsOnline;
        CreatedAt = room.CreatedAt;
        HasPassword = room.HasPassword;
        Limits = room.Limits;
        Rules = room.Rules;
    }

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="RoomInfo"/>
    /// </summary>
    /// <remarks>
    /// Нужен для сериализации
    /// </remarks>
    public RoomInfo() { }
}
