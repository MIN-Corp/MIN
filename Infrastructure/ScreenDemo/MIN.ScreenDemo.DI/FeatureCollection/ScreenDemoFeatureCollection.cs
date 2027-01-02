using MIN.ScreenDemo.Services.Contracts.Interfaces;

namespace MIN.ScreenDemo.DI.FeatureCollection;

/// <inheritdoc cref="IScreenDemoFeatureCollection"/>
public class ScreenDemoFeatureCollection : IScreenDemoFeatureCollection
{
    /// <inheritdoc cref="IScreenDemoStateService"/>
    public IScreenDemoStateService State { get; }

    /// <inheritdoc cref="IScreenDemoPlaybackService"/>
    public IScreenDemoPlaybackService Playback { get; }

    /// <inheritdoc cref="IScreenDemoTransmitter"/>
    public IScreenDemoTransmitter Transmitter { get; }

    /// <inheritdoc cref="IChatScreenDemoService"/>
    public IChatScreenDemoService Chat { get; }

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ScreenDemoFeatureCollection"/>
    /// </summary>
    public ScreenDemoFeatureCollection(IScreenDemoStateService state,
        IScreenDemoPlaybackService playback,
        IScreenDemoTransmitter transmitter,
        IChatScreenDemoService chat)
    {
        State = state;
        Playback = playback;
        Transmitter = transmitter;
        Chat = chat;
    }
}
