using MIN.Cli.Contracts.Models;
using MIN.Core.Entities;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Events;
using MIN.Core.Handlers.Contracts.Constants;
using MIN.Core.Services.Contracts.Exceptions;
using MIN.Core.Services.Contracts.Interfaces.Lifecycle;
using MIN.Core.Services.Contracts.Models;
using MIN.Core.Transport.Contracts.Interfaces;

namespace MIN.Cli.Infrastructure.Services;

/// <summary>
/// Подключение к комнате без интерфейса: повторяет политику RoomConnectionUiService.JoinAsync
/// </summary>
public class RoomJoinService
{
    private readonly IRoomLifecycleManager lifecycle;
    private readonly IEventBus eventBus;
    private readonly TimeSpan waitTimeout;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="RoomJoinService"/>
    /// </summary>
    /// <param name="lifecycle"><see cref="IRoomLifecycleManager"/></param>
    /// <param name="eventBus"><see cref="IEventBus"/></param>
    /// <param name="waitTimeout">Таймаут ожидания полной загрузки комнаты (по умолчанию 15 секунд)</param>
    public RoomJoinService(IRoomLifecycleManager lifecycle, IEventBus eventBus, TimeSpan? waitTimeout = null)
    {
        this.lifecycle = lifecycle;
        this.eventBus = eventBus;
        this.waitTimeout = waitTimeout ?? TimeSpan.FromSeconds(15);
    }

    /// <summary>
    /// Подключиться и дождаться полной загрузки состояния комнаты
    /// </summary>
    public async Task<RoomJoinOutcome> JoinAsync(IEndpoint endpoint, Guid? expectedRoomId, string? password, CancellationToken ct)
    {
        var settled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var room = null as Room;
        var passwordRejected = false;
        var result = default(ConnectionResult);

        Task OnErrorOccurred(ErrorOccurredEvent e, CancellationToken cancellationToken)
        {
            if (e.RoomId != result.RoomId)
            {
                return Task.CompletedTask;
            }

            if (e.NeedToDisconnect && e.ErrorMessage != null && e.ErrorMessage.Contains(RoomPasswordConstants.WrongPasswordMessage))
            {
                passwordRejected = true;
            }

            if (e.NeedToDestroy)
            {
                lifecycle.MarkRoomForDeletion(result.RoomId);
                _ = lifecycle.DisconnectAsync(result.RoomId, result.ConnectionId);
            }

            settled.TrySetResult(false);
            return Task.CompletedTask;
        }

        Task OnRoomStateChanged(RoomStateChangedEvent e, CancellationToken _)
        {
            if (e.Room.Id != result.RoomId)
            {
                return Task.CompletedTask;
            }

            room = e.Room;
            settled.TrySetResult(true);
            return Task.CompletedTask;
        }

        using var errorToken = eventBus.Subscribe<ErrorOccurredEvent>(OnErrorOccurred);
        using var stateToken = eventBus.Subscribe<RoomStateChangedEvent>(OnRoomStateChanged);

        try
        {
            result = await lifecycle.ConnectAsync(endpoint, expectedRoomId, password, ct);
            var joined = await settled.Task.WaitAsync(waitTimeout, ct);

            return new RoomJoinOutcome { Room = joined ? room : null, PasswordRejected = passwordRejected };
        }
        catch (RoomIdentityMismatchException ex)
        {
            return new RoomJoinOutcome { Mismatch = ex, PasswordRejected = passwordRejected };
        }
        catch (OperationCanceledException)
        {
            return new RoomJoinOutcome { ErrorMessage = "Подключение отменено", PasswordRejected = passwordRejected };
        }
        catch (Exception ex)
        {
            return new RoomJoinOutcome { ErrorMessage = ex.Message, PasswordRejected = passwordRejected };
        }
    }
}
