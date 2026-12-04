using MIN.Core.Entities.Contracts.Enums;

namespace MIN.ScreenDemo.Services.Contracts.Constants;

/// <summary>
/// Профили качества демонстрации экрана, выбираемые хостом комнаты
/// </summary>
public static class ScreenDemoQualityProfile
{
    /// <summary>
    /// Получить параметры передачи (частота кадров, максимальная высота, битрейт) для качества
    /// </summary>
    public static (int Fps, int MaxFrameHeight, int TargetBitrateKbps) Get(RoomScreenDemoQuality quality)
        => quality switch
        {
            RoomScreenDemoQuality.Low => (15, 720, 1_200),
            RoomScreenDemoQuality.High => (30, 1440, 6_000),
            _ => (30, 1080, 3_000),
        };
}
