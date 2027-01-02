namespace MIN.Core.Services.Contracts.Interfaces.Roles;

/// <summary>
/// Белый список команд, доступных администраторам удалённо
/// </summary>
public interface IAdminCommandWhitelist
{
    /// <summary>
    /// Проверить, разрешена ли команда для удалённого выполнения
    /// </summary>
    bool IsAllowed(string commandName);
}
