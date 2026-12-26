using System.Diagnostics;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Events;
using MIN.Core.Handlers.Contracts;
using MIN.Core.Handlers.Contracts.Dispatcher;
using MIN.Core.Handlers.Contracts.Models;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Services.Contracts.Interfaces.Messaging;
using MIN.Core.Services.Contracts.Interfaces.Moderation;
using MIN.Core.Services.Contracts.Interfaces.Persistence;
using MIN.Core.Stores.Contracts.Registries.Models;
using MIN.Core.SubRooms.Contracts.Interfaces.Messages;
using MIN.Helpers.Contracts.Constants;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Helpers.Contracts.Models.Enums;

namespace MIN.Core.Handlers.Dispatcher;

/// <inheritdoc cref="IMessageDispatcher"/>
public sealed class MessageDispatcher : IMessageDispatcher
{
    private readonly IEnumerable<IMessageHandler> handlers;
    private readonly IMessageSender messageSender;
    private readonly IEventBus eventBus;
    private readonly IRoomPersistenceService roomPersistenceService;
    private readonly INetworkErrorHandler errorHandler;
    private readonly ILoggerProvider logger;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="MessageDispatcher"/>
    /// </summary>
    public MessageDispatcher(IEnumerable<IMessageHandler> handlers,
        IMessageSender messageSender,
        IEventBus eventBus,
        IRoomPersistenceService roomPersistenceService,
        INetworkErrorHandler errorHandler,
        ILoggerProvider logger)
    {
        this.handlers = handlers;
        this.messageSender = messageSender;
        this.eventBus = eventBus;
        this.roomPersistenceService = roomPersistenceService;
        this.errorHandler = errorHandler;
        this.logger = logger;
    }

    /// <inheritdoc />
    public async Task DispatchAsync(IMessage message, MessageContext context, IEnumerable<Guid>? broadcastExcludeIds)
    {
        var applicableHandlers = handlers
            .Where(h => h.HandledTypes.Contains(message.TypeTag))
            .OrderBy(h => h.Priority)
            .ToList();

        if (applicableHandlers.Count == 0)
        {
            throw new NotImplementedException($"Не зарегистрирован обработчик для {message.TypeTag}");
        }

        roomPersistenceService.MarkDirty(context.RoomContext.RoomId);

        var routingDone = false;
        foreach (var handler in applicableHandlers)
        {
            try
            {
                var excludeIds = broadcastExcludeIds as Guid[] ?? broadcastExcludeIds?.ToArray();
                if (excludeIds?.Contains(context.SelfId) == true && context.Role == Role.Host)
                {
                    if (!routingDone)
                    {
                        try
                        {
                            await HandleServerMessageRouting(message, context, excludeIds).ConfigureAwait(false);
                        }
                        finally
                        {
                            // Ровно одна попытка маршрутизации на сообщение, даже если она упала
                            routingDone = true;
                        }
                    }

                    continue;
                }

                var handlerSw = Profiling.IsEnabled ? Stopwatch.StartNew() : null;

                var result = await handler.HandleAsync(message, context).ConfigureAwait(false);

                if (handlerSw != null)
                {
                    handlerSw.Stop();
                    logger.Log($"[PROFILE] handler {handler.GetType().Name} for {message.GetType().Name}" +
                               $" = {handlerSw.Elapsed.TotalMilliseconds:F1} ms (thread {Environment.CurrentManagedThreadId})",
                               durationMs: handlerSw.Elapsed.TotalMilliseconds);
                }

                if (!result.IsSuccess)
                {
                    logger.Log($"Обработчик {handler.GetType().Name} провалился: {result.ErrorMessage}", LogLevel.Error);
                    if (result.ShowErrorMessage)
                    {
                        await PublishErrorEvent(result.ErrorMessage ?? "Неизвестная ошибка", context,
                            needToDisconnect: context.Role == Role.Client && result.CriticalErrorForConnection, result.CriticalErrorForDestroy).ConfigureAwait(false);
                    }

                    if (result.StopPropagation)
                    {
                        break;
                    }

                    continue;
                }

                if (result.Response != null)
                {
                    result.Response.SenderId = context.SelfId;
                    if (context.ConnectionId == CoreRegistryConstants.LocalConnectionId)
                    {
                        await DispatchAsync(result.Response, context, excludeIds).ConfigureAwait(false);
                    }
                    else
                    {
                        await messageSender.SendAsync(result.Response, context.RoomContext.RoomId, context.ConnectionId, context.CancellationToken)
                            .ConfigureAwait(false);
                    }
                }

                if (result.ResultEvent != null)
                {
                    await eventBus.PublishAsync(result.ResultEvent, context.CancellationToken).ConfigureAwait(false);
                }

                if (result.ErrorMessage != null)
                {
                    if (message.SenderId == context.SelfId && context.Role == Role.Host)
                    {
                        await PublishErrorEvent(result.ErrorMessage, context, needToDisconnect: false).ConfigureAwait(false);
                    }
                    else
                    {
                        var errorConnectionId = context.ConnectionId;

                        if (errorConnectionId == CoreRegistryConstants.LocalConnectionId
                            && message.SenderId != context.SelfId
                            && context.RoomContext.Connections.TryGetConnectionIdFromParticipantId(message.SenderId, out var senderConnection))
                        {
                            errorConnectionId = senderConnection;
                        }

                        try
                        {
                            await errorHandler.SendErrorToConnectionAsync(result.ErrorMessage, errorConnectionId,
                                context.RoomContext.RoomId, result.CriticalErrorForConnection,
                                kickParticipant: result.KickParticipant).ConfigureAwait(false);
                        }
                        catch (Exception ex)
                        {
                            logger.Log($"Не удалось доставить ошибку «{result.ErrorMessage}»: {ex.Message}", LogLevel.Warning);
                        }
                    }

                    if (result.StopPropagation)
                    {
                        break;
                    }

                    continue;
                }

                if (result.StopPropagation)
                {
                    break;
                }

                if (context.Role != Role.Host || routingDone)
                {
                    continue;
                }

                try
                {
                    await HandleServerMessageRouting(message, context, excludeIds).ConfigureAwait(false);
                }
                finally
                {
                    // Ровно одна попытка маршрутизации на сообщение, даже если она упала
                    routingDone = true;
                }
            }
            catch (Exception ex)
            {
                logger.Log($"Handler {handler.GetType().Name} threw exception: {ex.Message}", LogLevel.Error);
                await PublishErrorEvent(ex.Message, context, needToDisconnect: context.Role == Role.Client)
                    .ConfigureAwait(false);
            }
        }
    }

    private async Task HandleServerMessageRouting(IMessage message, MessageContext context, IEnumerable<Guid>? broadcastExcludeIds)
    {
        if (message.IsPublic)
        {
            var roomParticipantsIds = context.RoomContext.Participants.GetParticipants().Select(x => x.Id);
            var excludeConnectionIds = new List<Guid>();

            if (context.RoomContext.Connections.TryGetConnectionIdFromParticipantId(message.SenderId, out var senderConnectionId))
            {
                excludeConnectionIds.Add(senderConnectionId);
            }

            var participantsIds = roomParticipantsIds as Guid[] ?? roomParticipantsIds.ToArray();
            excludeConnectionIds.AddRange(broadcastExcludeIds?
                                              .Where(participantsIds.Contains)
                                              .Where(id => context.RoomContext.Connections.TryGetConnectionIdFromParticipantId(id, out _))
                                              .Select(context.RoomContext.Connections.GetConnectionIdFromParticipantId)
                                          ?? []);

            if (message is IWithinSubRoom withinSubRoomMessage)
            {
                var subRoomParticipants = context.RoomContext.SubRooms.GetParticipantIds(withinSubRoomMessage.SubRoomId);
                excludeConnectionIds.AddRange(participantsIds.Except(subRoomParticipants)
                    .Where(id => context.RoomContext.Connections.TryGetConnectionIdFromParticipantId(id, out _))
                    .Select(context.RoomContext.Connections.GetConnectionIdFromParticipantId));

                if (participantsIds.Length - excludeConnectionIds.Distinct().Count() <= 0)
                {
                    logger.Log($"[Dispatcher] Сообщение {message.TypeTag} в подкомнату {withinSubRoomMessage.SubRoomId} не имеет получателей (все исключены)", LogLevel.Warning);
                }
            }

            try
            {
                await messageSender.BroadcastAsync(message, context.RoomContext.RoomId, excludeConnectionIds, context.CancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                logger.Log($"Широковещательная отправка в комнате {context.RoomContext.RoomId} прервалась", LogLevel.Warning);
            }
        }
        else if (message.RecipientId != null)
        {
            if (!context.RoomContext.Connections.TryGetConnectionIdFromParticipantId(message.RecipientId ?? Guid.Empty, out var recipientConnectionId))
            {
                logger.Log($"Не удалось найти участника с id {message.RecipientId} во время маршрутизации приватного сообщения", LogLevel.Error);
                return;
            }

            if (recipientConnectionId != CoreRegistryConstants.LocalConnectionId)
            {
                try
                {
                    await messageSender.SendAsync(message, context.RoomContext.RoomId, recipientConnectionId, context.CancellationToken)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    logger.Log($"Отправка приватного сообщения в комнате {context.RoomContext.RoomId} прервалась", LogLevel.Warning);
                }
            }
        }
    }

    private async Task PublishErrorEvent(string message, MessageContext context, bool needToDisconnect, bool needToDestroy = false)
        => await eventBus.PublishAsync(new ErrorOccurredEvent()
        {
            ErrorMessage = message,
            NeedToDisconnect = needToDisconnect,
            NeedToDestroy = needToDestroy,
            RoomId = context.RoomContext.RoomId
        }, context.CancellationToken).ConfigureAwait(false);
}
