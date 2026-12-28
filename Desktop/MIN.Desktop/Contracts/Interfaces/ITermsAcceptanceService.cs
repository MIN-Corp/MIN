using System.Threading.Tasks;

namespace MIN.Desktop.Contracts.Interfaces;

/// <summary>
/// Сервис принятия условий использования
/// </summary>
public interface ITermsAcceptanceService
{
    /// <summary>
    /// Убедиться, что пользователь принял актуальные условия.
    /// При необходимости показывает окно и сохраняет версию.
    /// </summary>
    /// <returns>True — условия приняты, действие можно продолжать</returns>
    Task<bool> EnsureAcceptedAsync();

    /// <summary>
    /// Показать условия в режиме просмотра (без принятия)
    /// </summary>
    Task ShowAsync();
}
