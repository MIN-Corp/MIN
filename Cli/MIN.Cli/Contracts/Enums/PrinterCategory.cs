namespace MIN.Cli.Contracts.Enums;

/// <summary>
/// Категории событий для фильтра вывода принтера
/// </summary>
public enum PrinterCategory
{
    /// <summary>
    /// Текстовые сообщения
    /// </summary>
    Chat,

    /// <summary>
    /// Вход/выход участников
    /// </summary>
    Participants,

    /// <summary>
    /// Передача файлов
    /// </summary>
    Files,

    /// <summary>
    /// Ошибки (всегда выводятся)
    /// </summary>
    Errors,

    /// <summary>
    /// Системные события
    /// </summary>
    System,
}
