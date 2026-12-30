using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Contracts.Messages;

namespace MIN.Core.Messaging.Stateless.RoomRelated.Admin;

/// <summary>
/// Удалённая команда администратора, выполняемая на хосте.
/// Отправляется приватно администратором хосту
/// </summary>
public sealed class AdminCommandMessage : BaseMessage
{
    /// <inheritdoc />
    public override MessageTypeTag TypeTag => MessageTypeTag.AdminCommand;

    /// <summary>
    /// Введённая команда (первое слово - имя команды)
    /// </summary>
    public required string Command { get; set; }
}
