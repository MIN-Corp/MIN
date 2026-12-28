using System.Security.Cryptography;
using System.Text;

namespace MIN.Core.Stores.Contracts.Interfaces;

/// <summary>
/// Хранилище фактов принятия правил комнат
/// </summary>
public interface IRoomRulesAcceptanceStore
{
    /// <summary>
    /// Вычислить хэш текста правил (для отслеживания изменений правил хостом)
    /// </summary>
    static string ComputeHash(string rules)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rules)));

    /// <summary>
    /// Принял ли локальный пользователь правила комнаты в актуальной версии
    /// </summary>
    bool IsAccepted(Guid roomId, string rulesHash);

    /// <summary>
    /// Зафиксировать принятие правил комнаты (затирает принятые версии правил этой же комнаты)
    /// </summary>
    void Accept(Guid roomId, string rulesHash);
}
