namespace MIN.Voice.Services.Contacts.Interfaces;

/// <summary>
/// Сервис для работы со звонками
/// </summary>
public interface IChatVoiceService
{
    /// <summary>
    /// Запросить обновление состояния звонка
    /// </summary>
    Task RequestCallStateAsync(Guid roomId, CancellationToken ct = default);

    /// <summary>
    /// Начать звонок в комнате
    /// </summary>
    Task StartCallAsync(Guid roomId, CancellationToken ct = default);

    /// <summary>
    /// Присоединиться к существующему звонку
    /// </summary>
    Task JoinCallAsync(Guid roomId, int subRoomId, CancellationToken ct = default);

    /// <summary>
    /// Покинуть звонок
    /// </summary>
    Task LeaveCallAsync(Guid roomId, int subRoomId, CancellationToken ct = default);
}
