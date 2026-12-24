namespace MIN.ScreenDemo.Services.Contracts.Constants;

/// <summary>
/// Константы передачи демонстрации экрана
/// </summary>
public class ScreenDemoConstants
{
    /// <summary>
    /// Целевой размер фрагмента кадра в байтах до кодирования сообщения.
    /// Датаграмма ~1.6 КБ (с base64 и обвязкой) помещается в один IP-пакет (меньше MTU 1500):
    /// без IP-фрагментации потеря одного фрагмента = потеря одного UDP-пакета,
    /// а не всех пакетов, входящих в датаграмму
    /// </summary>
    public const int FragmentTargetSize = 1200;

    /// <summary>
    /// Максимальное количество фрагментов на один кадр.
    /// Ключевой кадр 1080p при пике ~150 КБ / 1.2 КБ = ~128 фрагментов — запас достаточен
    /// </summary>
    public const int MaxFragmentsPerFrame = 256;

    /// <summary>
    /// Частота дискретизации звука демонстрации
    /// </summary>
    public const int AudioSampleRate = 48_000;

    /// <summary>
    /// Число каналов звука демонстрации
    /// </summary>
    public const int AudioChannels = 2;

    /// <summary>
    /// Длительность одного звукового кадра, мс
    /// </summary>
    public const int AudioFrameDurationMs = 20;

    /// <summary>
    /// Размер звукового кадра в байтах: 48000 * 2 канала * 2 байта / 1000 * 20
    /// </summary>
    public const int AudioFrameBytes = AudioSampleRate * AudioChannels * 2 / 1000 * AudioFrameDurationMs;

    /// <summary>
    /// Порог тишины (RMS в отсчётах s16, максимум 32767): кадры тише не отправляются.
    /// Loopback-тишина — точные нули, порог отсекает только цифровой ноль и мусор.
    /// </summary>
    public const int AudioSilenceRms = 2;
}
