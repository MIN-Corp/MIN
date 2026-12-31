namespace MIN.Core.Services.Contracts.Interfaces.Roles;

/// <summary>
/// Отправка удалённых команд хосту от имени администратора (клиентская сторона)
/// </summary>
public interface IAdminCommandService
{
    /// <summary>
    /// Отправить команду хосту комнаты
    /// </summary>
    Task SendCommandAsync(Guid roomId, string command, CancellationToken cancellationToken = default);
}
