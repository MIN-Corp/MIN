using MIN.Core.Entities.Contracts.Models;

namespace MIN.Core.Entities.Contracts.Interfaces;

/// <summary>
/// Данные комнаты
/// </summary>
public interface IRoomData
{
    /// <summary>
    /// Идентификатор
    /// </summary>
    Guid Id { get; }

    /// <summary>
    /// Имя комнаты
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Хост комнаты
    /// </summary>
    ParticipantInfo HostParticipant { get; }

    /// <summary>
    /// Максимальное количество участников (0 — без лимита)
    /// </summary>
    int MaximumParticipants { get; }

    /// <summary>
    /// Количество участников в сети (статусы Online и Typing)
    /// </summary>
    int OnlineParticipantsCount { get; }

    /// <summary>
    /// Текущее количество участников
    /// </summary>
    int ParticipantCount { get; }

    /// <summary>
    /// Всего количество сообщений
    /// </summary>
    int TotalMessageCount { get; }

    /// <summary>
    /// Подключён ли локальный пользователь к комнате (или хостит её)
    /// </summary>
    bool IsOnline { get; }

    /// <summary>
    /// Дата создания комнаты
    /// </summary>
    DateTime CreatedAt { get; }

    /// <summary>
    /// Защищена ли комната паролем
    /// </summary>
    bool HasPassword { get; }

    /// <summary>
    /// Ограничения комнаты, устанавливаемые хостом (null, если неизвестны)
    /// </summary>
    RoomLimits? Limits { get; set; }

    /// <summary>
    /// Правила комнаты, задаваемые хостом (null — не заданы)
    /// </summary>
    string? Rules { get; set; }
}
