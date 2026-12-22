namespace MIN.Core.Stores.Contracts.Constants;

/// <summary>
/// Конфигурация для Store
/// </summary>
public class StoreConstants
{
    /// <summary>
    /// Размер страницы сообщений
    /// </summary>
    public const int MessagesPageSize = 25;

    /// <summary>
    /// Максимальное количество сообщений в памяти комнаты (защита от переполнения)
    /// </summary>
    public const int MaxStoredMessages = 10_000;
}
