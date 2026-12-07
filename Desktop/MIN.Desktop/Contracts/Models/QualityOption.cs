using MIN.Core.Entities.Contracts.Enums;

namespace MIN.Desktop.Contracts.Models;

/// <summary>
/// Вариант качества демонстрации экрана для выпадающего списка
/// </summary>
/// <param name="Quality">Значение лимита</param>
/// <param name="DisplayName">Отображаемое название</param>
public sealed record QualityOption(RoomScreenDemoQuality Quality, string DisplayName);
