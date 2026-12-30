namespace MIN.Helpers.Updates.Contracts.Models;

/// <summary>
/// Модель для получения данных обновления
/// </summary>
public class UpdateCheckResult
{
    /// <summary>
    /// Доступно ли обновление
    /// </summary>
    public bool IsUpdateAvailable { get; set; }

    /// <summary>
    /// Последняя версия
    /// </summary>
    public string? LatestVersion { get; set; }

    /// <summary>
    /// Ссылка на релиз
    /// </summary>
    public string? ReleaseUrl { get; set; }

    /// <summary>
    /// Новости
    /// </summary>
    public string? ReleaseNotes { get; set; }

    /// <summary>
    /// Поддерживается ли автообновление текущей установки приложения
    /// </summary>
    public bool IsSupported { get; set; } = true;

    /// <summary>
    /// Сообщение об ошибке проверки (null, если проверка прошла успешно)
    /// </summary>
    public string? Error { get; set; }
}
