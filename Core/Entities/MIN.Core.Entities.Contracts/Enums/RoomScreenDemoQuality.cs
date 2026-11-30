namespace MIN.Core.Entities.Contracts.Enums;

/// <summary>
/// Качество демонстрации экрана, выбираемое хостом комнаты
/// </summary>
public enum RoomScreenDemoQuality
{
    /// <summary>
    /// Низкое качество: низкое разрешение, низкий битрейт
    /// </summary>
    Low,

    /// <summary>
    /// Среднее качество
    /// </summary>
    Medium,

    /// <summary>
    /// Высокое качество: максимальное разрешение и битрейт
    /// </summary>
    High
}
