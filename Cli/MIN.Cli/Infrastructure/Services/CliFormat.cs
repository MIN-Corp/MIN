namespace MIN.Cli.Infrastructure.Services;

/// <summary>
/// Форматирование величин для вывода CLI
/// </summary>
public static class CliFormat
{
    /// <summary>
    /// Форматировать размер в байтах
    /// </summary>
    public static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} Б",
        < 1024 * 1024 => $"{(double)bytes / 1024:F1} КБ",
        < 1024L * 1024 * 1024 => $"{(double)bytes / (1024 * 1024):F1} МБ",
        _ => $"{(double)bytes / (1024L * 1024 * 1024):F1} ГБ",
    };
}
