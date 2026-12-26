namespace MIN.Core.Identity.Contracts.Helpers;

/// <summary>
/// Очищает имя участника от запрещённых символов и ограничивает длину
/// </summary>
public static class ParticipantNameSanitizer
{
    /// <summary>
    /// Максимальная длина имени участника
    /// </summary>
    public const int MaxNameLength = 70;

    /// <summary>
    /// Запрещённые в имени символы: недопустимые в именах файлов Windows плюс управляющие символы
    /// </summary>
    public readonly static char[] ForbiddenCharacters = "\"<>|:/\\?*"
        .ToCharArray()
        .Concat(Enumerable.Range(0, 32).Select(i => (char)i))
        .ToArray();

    /// <summary>
    /// Убирает запрещённые символы, обрезает пробелы и ограничивает длину имени
    /// </summary>
    public static string Sanitize(string? name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return string.Empty;
        }

        var sanitized = new string(name.Where(c => Array.IndexOf(ForbiddenCharacters, c) < 0).ToArray()).Trim();

        return sanitized.Length <= MaxNameLength ? sanitized : sanitized[..MaxNameLength];
    }
}
