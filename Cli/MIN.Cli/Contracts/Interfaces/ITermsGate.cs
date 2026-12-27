namespace MIN.Cli.Contracts.Interfaces;

/// <summary>
/// Промпт принятия условий использования в консоли
/// </summary>
public interface ITermsGate
{
    /// <summary>
    /// Убедиться, что условия актуальной версии приняты (иначе — вывод и запрос)
    /// </summary>
    /// <param name="autoAccept">True — принять без вопроса (для автоматизации, --accept-terms)</param>
    /// <param name="ct">Токен отмены действия</param>
    Task<bool> EnsureAcceptedAsync(bool autoAccept, CancellationToken ct);

    /// <summary>
    /// Вывести полный текст условий
    /// </summary>
    void PrintTerms();
}
