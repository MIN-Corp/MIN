using MIN.Sessions.Core.Services.Contracts.Interfaces;

namespace MIN.Sessions.Core.DI.FeatureCollection;

/// <inheritdoc cref="ISessionFeatureCollection"/>
public class SessionFeatureCollection : ISessionFeatureCollection
{
    /// <inheritdoc cref="ISessionScanner"/>
    public ISessionScanner Scanner { get; }

    /// <inheritdoc cref="IChatSessionService"/>
    public IChatSessionService Chat { get; }

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="SessionFeatureCollection"/>
    /// </summary>
    public SessionFeatureCollection(ISessionScanner scanner, IChatSessionService chat)
    {
        Scanner = scanner;
        Chat = chat;
    }
}
