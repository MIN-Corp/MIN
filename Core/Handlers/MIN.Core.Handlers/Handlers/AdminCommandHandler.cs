using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Events.Events;
using MIN.Core.Handlers.Contracts.Base;
using MIN.Core.Handlers.Contracts.Exceptions;
using MIN.Core.Handlers.Contracts.Models;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Messaging.Stateless.RoomRelated.Admin;
using MIN.Core.Services.Contracts.Interfaces.Roles;
using MIN.Helpers.Contracts.Interfaces;

namespace MIN.Core.Handlers.Handlers;

/// <summary>
/// Обработчик удалённых команд администратора:
/// на хосте - проверяет права и исполняет команду,
/// на клиенте - публикует событие с результатом
/// </summary>
internal sealed class AdminCommandHandler : BaseHandler
{
    private readonly IRoleService roleService;
    private readonly IAdminCommandWhitelist whitelist;
    private readonly IRemoteCommandExecutor executor;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="AdminCommandHandler"/>
    /// </summary>
    public AdminCommandHandler(IRoleService roleService,
        IAdminCommandWhitelist whitelist,
        IRemoteCommandExecutor executor,
        ILoggerProvider logger) : base(logger)
    {
        this.roleService = roleService;
        this.whitelist = whitelist;
        this.executor = executor;
    }

    /// <inheritdoc />
    public override IEnumerable<MessageTypeTag> HandledTypes
        => [MessageTypeTag.AdminCommand, MessageTypeTag.AdminCommandResponse];

    /// <inheritdoc />
    protected override async Task<HandlerResult> HandleAsync(IMessage message, MessageContext context)
    {
        switch (message)
        {
            case AdminCommandMessage commandMessage:
                return await HandleCommandAsync(commandMessage, context);

            case AdminCommandResponseMessage responseMessage:
                return HandlerResult.WithEvent(new AdminCommandResponseEvent
                {
                    RoomId = context.RoomContext.RoomId,
                    Command = responseMessage.Command,
                    Output = responseMessage.Output,
                    IsSuccess = responseMessage.IsSuccess,
                });

            default:
                throw new HandlerTypeMismatch(this, message);
        }
    }

    private async Task<HandlerResult> HandleCommandAsync(AdminCommandMessage commandMessage, MessageContext context)
    {
        if (context.Role != Role.Host)
        {
            return HandlerResult.Success(stopPropagation: true);
        }

        var roomId = context.RoomContext.RoomId;

        // Личность отправителя определяем по соединению, а не по SenderId
        if (!context.RoomContext.Connections.TryGetParticipantFromConnectionId(context.ConnectionId, out var sender))
        {
            LogWarning($"Команда от неизвестного соединения {context.ConnectionId} отклонена");
            return HandlerResult.Success(stopPropagation: true);
        }

        if (roleService.GetRole(roomId, sender.Id) != ParticipantRole.Admin)
        {
            return Denied(commandMessage.Command, "Недостаточно прав для выполнения команд на хосте", sender.Id);
        }

        var commandName = commandMessage.Command.Trim()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault();

        if (commandName is null)
        {
            return Denied(commandMessage.Command, "Пустая команда", sender.Id);
        }

        if (!whitelist.IsAllowed(commandName))
        {
            return Denied(commandMessage.Command, $"Команда недоступна удалённо: {commandName}", sender.Id);
        }

        string output;

        try
        {
            output = await executor.ExecuteAsync(commandMessage.Command, roomId, context.CancellationToken);
        }
        catch (Exception ex)
        {
            LogError($"Ошибка выполнения команды «{commandMessage.Command}»: {ex.Message}");
            return Denied(commandMessage.Command, ex.Message, sender.Id);
        }

        LogInfo($"Администратор {sender.Name} выполнил команду «{commandMessage.Command}»");

        return HandlerResult.WithResponse(new AdminCommandResponseMessage
        {
            RecipientId = sender.Id,
            Command = commandMessage.Command,
            Output = output,
            IsSuccess = true,
        });
    }

    private static HandlerResult Denied(string command, string reason, Guid recipientId)
        => HandlerResult.WithResponse(new AdminCommandResponseMessage
        {
            RecipientId = recipientId,
            Command = command,
            Output = reason,
            IsSuccess = false,
        });
}
