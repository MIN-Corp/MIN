using System.Collections.Concurrent;
using MIN.Core.Services.Contracts.Interfaces.Moderation;

namespace MIN.Core.Services.Moderation;

/// <inheritdoc cref="ISlowModeService"/>
public sealed class SlowModeService : ISlowModeService
{
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, DateTime>> lastActionTimesByRoom = new();

    bool ISlowModeService.TryAcquire(Guid roomId, Guid participantId, TimeSpan cooldown, out TimeSpan remaining)
    {
        remaining = TimeSpan.Zero;

        if (cooldown <= TimeSpan.Zero)
        {
            return true;
        }

        var now = DateTime.UtcNow;
        var lastActionTimes = lastActionTimesByRoom.GetOrAdd(roomId, _ => []);

        lock (lastActionTimes)
        {
            if (lastActionTimes.TryGetValue(participantId, out var lastActionTime)
                && now - lastActionTime < cooldown)
            {
                remaining = cooldown - (now - lastActionTime);
                return false;
            }

            lastActionTimes[participantId] = now;
            return true;
        }
    }

    void ISlowModeService.ClearRoom(Guid roomId)
        => lastActionTimesByRoom.TryRemove(roomId, out _);

    void ISlowModeService.ClearParticipant(Guid roomId, Guid participantId)
    {
        if (!lastActionTimesByRoom.TryGetValue(roomId, out var lastActionTimes))
        {
            return;
        }

        lock (lastActionTimes)
        {
            lastActionTimes.TryRemove(participantId, out _);
        }
    }
}
