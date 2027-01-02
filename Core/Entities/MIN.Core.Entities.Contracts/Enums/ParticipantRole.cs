namespace MIN.Core.Entities.Contracts.Enums;

/// <summary>
/// Роль участника в комнате
/// </summary>
public enum ParticipantRole
{
    /// <summary>
    /// Обычный участник без дополнительных прав
    /// </summary>
    Member,

    /// <summary>
    /// Администратор - может удалённо выполнять команды хоста
    /// </summary>
    Admin
}
