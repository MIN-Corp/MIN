using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Contracts.Messages;

namespace MIN.Core.Messaging.Stateless.RoomRelated.Admin;

/// <summary>
/// Результат выполнения удалённой команды администратора.
/// Отправляется хостом приватно только запросившему администратору
/// </summary>
public sealed class AdminCommandResponseMessage : BaseMessage
{
    /// <inheritdoc />
    public override MessageTypeTag TypeTag => MessageTypeTag.AdminCommandResponse;

    /// <summary>
    /// Выполненная команда
    /// </summary>
    public required string Command { get; set; }

    /// <summary>
    /// Вывод команды или причина отказа
    /// </summary>
    public string Output { get; set; } = string.Empty;

    /// <summary>
    /// Успешно ли выполнилась команда
    /// </summary>
    public bool IsSuccess { get; set; }
}
