using MIN.Core.Events.Contracts.Models;
using MIN.Sessions.Core.Messaging.Models;
using MIN.Sessions.Core.Services.Contracts.Models;

namespace MIN.Sessions.Core.Events;

/// <summary>
/// События пересканирования папок скаченных сессий
/// </summary>
public sealed record SessionRescanCompletedEvent : BaseEvent
{
    /// <summary>
    /// Список скаченных сессий
    /// </summary>
    public required Dictionary<string, Session> DownloadedSessions { get; set; }
}
