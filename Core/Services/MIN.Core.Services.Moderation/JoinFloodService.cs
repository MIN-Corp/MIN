using System.Collections.Concurrent;
using MIN.Core.Services.Contracts.Interfaces.Moderation;

namespace MIN.Core.Services.Moderation;

/// <inheritdoc cref="IJoinFloodService"/>
public sealed class JoinFloodService : IJoinFloodService
{
    private readonly ConcurrentDictionary<(Guid RoomId, string Ip), Queue<DateTime>> attemptsByRoomIp = new();

    bool IJoinFloodService.TryRegisterJoinAttempt(Guid roomId, string ip, TimeSpan window, int maxAttempts, out TimeSpan retryAfter)
    {
        retryAfter = TimeSpan.Zero;

        if (maxAttempts <= 0 || window <= TimeSpan.Zero)
        {
            return true;
        }

        var now = DateTime.UtcNow;
        var attempts = attemptsByRoomIp.GetOrAdd((roomId, ip), _ => new Queue<DateTime>());

        lock (attempts)
        {
            while (attempts.Count > 0 && now - attempts.Peek() >= window)
            {
                attempts.Dequeue();
            }

            if (attempts.Count >= maxAttempts)
            {
                retryAfter = window - (now - attempts.Peek());
                return false;
            }

            attempts.Enqueue(now);
            return true;
        }
    }

    void IJoinFloodService.ClearRoom(Guid roomId)
    {
        foreach (var key in attemptsByRoomIp.Keys.Where(k => k.RoomId == roomId).ToList())
        {
            attemptsByRoomIp.TryRemove(key, out _);
        }
    }
}
