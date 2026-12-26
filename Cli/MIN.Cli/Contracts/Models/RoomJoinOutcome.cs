using MIN.Core.Entities;
using MIN.Core.Services.Contracts.Exceptions;

namespace MIN.Cli.Contracts.Models;

/// <summary>
/// Итог попытки подключения к комнате
/// </summary>
public class RoomJoinOutcome
{
    /// <summary>
    /// Подключённая комната (null при неудаче)
    /// </summary>
    public Room? Room { get; init; }

    /// <summary>
    /// Пароль был отклонён комнатой
    /// </summary>
    public bool PasswordRejected { get; init; }

    /// <summary>
    /// Комната по адресу отличается от ожидаемой
    /// </summary>
    public RoomIdentityMismatchException? Mismatch { get; init; }

    /// <summary>
    /// Сообщение об ошибке (если подключение не состоялось)
    /// </summary>
    public string? ErrorMessage { get; init; }
}
