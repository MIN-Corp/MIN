namespace MIN.Helpers.Contracts.Texts;

/// <summary>
/// Условия использования приложения
/// </summary>
public static class TermsConditions
{
    /// <summary>
    /// Версия условий.
    /// MODIFY WHEN: При изменении текста условий пользования увеличьте номер —
    /// приложение повторно запросит согласие у пользователей.
    /// Должна совпадать с редакцией в TERMS.md
    /// </summary>
    public const int Version = 1;

    private readonly static string text = LoadText();

    /// <summary>
    /// Полный текст условий
    /// </summary>
    public static string Text => text;

    private static string LoadText()
    {
        using var stream = typeof(TermsConditions).Assembly
           .GetManifestResourceStream("MIN.Helpers.Contracts.Texts.TermsConditions.md")
            ?? throw new InvalidOperationException("Встроенный файл условий не найден");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Replace("\r\n", "\n").Trim();
    }
}
