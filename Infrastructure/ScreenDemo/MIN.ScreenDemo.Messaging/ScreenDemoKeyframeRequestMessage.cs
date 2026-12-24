using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Contracts.Messages;

namespace MIN.ScreenDemo.Messaging;

/// <summary>
/// Запрос ключевого кадра от зрителя к демонстрирующему.
/// Отправляется при потере кадра, чтобы декодер восстановился по IDR
/// </summary>
public sealed class ScreenDemoKeyframeRequestMessage : BaseMessage
{
    /// <inheritdoc />
    public override MessageTypeTag TypeTag => MessageTypeTag.ScreenDemoKeyframeRequest;

    /// <inheritdoc />
    public override Guid? RecipientId { get; init; }

    /// <summary>
    /// Идентификатор подкомнаты демонстрации
    /// </summary>
    public int SubRoomId { get; init; }
}
