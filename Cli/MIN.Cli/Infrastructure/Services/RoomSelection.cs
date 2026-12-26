using MIN.Cli.Contracts.Interfaces;

namespace MIN.Cli.Infrastructure.Services;

/// <summary>
/// Хранит текущую выбранную комнату сессии
/// </summary>
public class RoomSelection : IRoomSelection
{
    /// <inheritdoc cref="IRoomSelection.CurrentRoomId" />
    public Guid? CurrentRoomId { get; private set; }

    /// <inheritdoc cref="IRoomSelection.SetRoom" />
    public void SetRoom(Guid roomId)
    {
        CurrentRoomId = roomId;
    }

    /// <inheritdoc cref="IRoomSelection.Clear" />
    public void Clear()
    {
        CurrentRoomId = null;
    }
}
