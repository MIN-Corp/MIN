using MIN.Core.Entities.Contracts.Enums;

namespace MIN.Core.Services.Contracts.Interfaces.Roles;

/// <summary>
/// Сервис управления ролями участников комнаты
/// </summary>
public interface IRoleService
{
    /// <summary>
    /// Получить роль участника в комнате
    /// </summary>
    /// <remarks>
    /// Отсутствие участника в словаре ролей означает <see cref="ParticipantRole.Member"/>
    /// </remarks>
    ParticipantRole GetRole(Guid roomId, Guid participantId);

    /// <summary>
    /// Назначить участнику роль
    /// </summary>
    /// <remarks>
    /// Обновляет словарь ролей, хранимую копию участника, помечает комнату изменённой,
    /// рассылает ParticipantUpdatedMessage и публикует
    /// "ParticipantRoleChangedEvent". Вызывается только на хосте
    /// </remarks>
    /// <returns>False - если комната не хостится или участник не найден</returns>
    Task<bool> SetRoleAsync(Guid roomId, Guid participantId, ParticipantRole role, CancellationToken cancellationToken = default);
}
