using MIN.ScreenDemo.Services.Contracts.Interfaces;

namespace MIN.ScreenDemo.DI.FeatureCollection;

/// <summary>
/// Набор функциональностей для ScreenDemo
/// </summary>
public interface IScreenDemoFeatureCollection
{
    /// <inheritdoc cref="IScreenDemoStateService"/>
    IScreenDemoStateService State { get; }

    /// <inheritdoc cref="IScreenDemoTransmitter"/>
    IScreenDemoTransmitter Transmitter { get; }

    /// <inheritdoc cref="IScreenDemoPlaybackService"/>
    IScreenDemoPlaybackService Playback { get; }

    /// <inheritdoc cref="IChatScreenDemoService"/>
    IChatScreenDemoService Chat { get; }
}
