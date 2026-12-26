namespace MIN.Core.Transport.UdpSockets.Helpers;

/// <summary>
/// Выбор udp соединений для выселения: неактивные по таймауту и наименее активные при переполнении
/// </summary>
public static class UdpConnectionEviction
{
    /// <summary>
    /// Выбрать id соединений, от которых не было активности дольше таймаута
    /// </summary>
    public static IReadOnlyList<Guid> SelectStale(IReadOnlyDictionary<Guid, DateTime> lastSeenUtcByConnectionId, DateTime now, TimeSpan idleTimeout)
        => lastSeenUtcByConnectionId
            .Where(x => now - x.Value >= idleTimeout)
            .Select(x => x.Key)
            .ToList();

    /// <summary>
    /// Выбрать id наименее активных соединений при переполнении лимита
    /// </summary>
    public static IReadOnlyList<Guid> SelectLeastActive(IReadOnlyDictionary<Guid, DateTime> lastSeenUtcByConnectionId, int maximumConnections)
    {
        if (lastSeenUtcByConnectionId.Count <= maximumConnections)
        {
            return [];
        }

        return lastSeenUtcByConnectionId
            .OrderBy(x => x.Value)
            .Take(lastSeenUtcByConnectionId.Count - maximumConnections)
            .Select(x => x.Key)
            .ToList();
    }
}
