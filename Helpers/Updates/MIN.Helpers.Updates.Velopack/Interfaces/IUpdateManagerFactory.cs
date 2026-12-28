using MIN.Helpers.Updates.Contracts.Models;

namespace MIN.Helpers.Updates.Velopack.Interfaces;

/// <summary>
/// Фабрика менеджеров обновлений
/// </summary>
public interface IUpdateManagerFactory
{
    /// <summary>
    /// Создать менеджер обновлений по конфигурации источника
    /// </summary>
    IVelopackUpdateManager Create(UpdateSourceConfig config);
}
