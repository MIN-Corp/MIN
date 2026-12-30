using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Transport.Contracts.Interfaces;
using MIN.Core.Transport.Contracts.Models;

namespace MIN.Core.Entities;

/// <summary>
/// Локальные настройки комнаты
/// </summary>
public record LocalRoomSettings
{
    /// <summary>
    /// Включены ли уведомления
    /// </summary>
    public bool NotificationsEnabled { get; set; } = true;

    /// <summary>
    /// Настройки глобальности сети
    /// </summary>
    public NetworkOptions NetworkOptions { get; set; }

    /// <summary>
    /// Время последнего сообщения, перед которым история была очищена
    /// </summary>
    /// <remarks>
    /// Null - если историю не очищали
    /// </remarks>
    public DateTime? HistoryWipedOutUpTo { get; set; }

    /// <summary>
    /// Участники, которых нужно кикнуть при следующей попытке входа
    /// </summary>
    public Dictionary<Guid, string> PendingKickParticipantIds { get; set; } = [];

    /// <summary>
    /// Забаненные участники комнаты
    /// </summary>
    /// <remarks>
    /// Ключ - Id участника. Переживает rehost и сохраняется в файл комнаты
    /// </remarks>
    public Dictionary<Guid, BanInfo> BannedParticipants { get; set; } = [];

    /// <summary>
    /// Добавленные вручную точки подключения (например, домен VPS)
    /// </summary>
    /// <remarks>
    /// Переживают rehost: хост заново подмешивает их после SetUpEndpoints
    /// </remarks>
    public List<IEndpoint> CustomEndpoints { get; set; } = [];

    /// <summary>
    /// Хеш-верификатор пароля комнаты
    /// </summary>
    /// <remarks>
    /// Null - если пароль не установлен. Переживает rehost и сохраняется в файл комнаты
    /// </remarks>
    public string? PasswordHash { get; set; }

    /// <summary>
    /// Роли участников комнаты
    /// </summary>
    /// <remarks>
    /// Ключ - Id участника. Отсутствие в словаре означает Member.
    /// Роль назначает только хост. Переживает rehost и сохраняется в файл комнаты
    /// </remarks>
    public Dictionary<Guid, ParticipantRole> ParticipantRoles { get; set; } = [];
}
