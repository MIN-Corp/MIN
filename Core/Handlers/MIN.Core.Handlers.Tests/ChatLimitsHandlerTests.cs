﻿using FluentAssertions;
 using MIN.Chat.Messaging;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Events.Events;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Messaging.Stateless.RoomRelated.Messages;
using MIN.Core.Messaging.Stateless.RoomRelated.RoomInfo;
using MIN.Core.Stores.Contracts.Models;
using MIN.Tests.Common;
using Moq;
using Xunit;

namespace MIN.Core.Handlers.Tests;

/// <summary>
/// Тесты серверных лимитов в обработчиках сообщений чата
/// </summary>
public class ChatLimitsHandlerTests : IDisposable
{
    private readonly HandlerTestFactory factory = new();
    private readonly Guid roomId = Guid.NewGuid();
    private readonly Guid selfId = Guid.NewGuid();

    /// <inheritdoc />
    public void Dispose() => factory.Dispose();

    /// <summary>
    /// Создать комнату с лимитами, зарегистрировать хостом и получить контекст
    /// </summary>
    private RoomContext CreateRoomWithLimits(Action<RoomLimits>? setupLimits = null)
    {
        var limits = new RoomLimits();
        setupLimits?.Invoke(limits);

        factory.RoomStore.Register(new Room
        {
            Id = roomId,
            Name = "Комната",
            HostParticipant = new ParticipantInfo { Id = selfId, Name = "Хост" },
            Limits = limits,
        });

        return factory.RoomFactory.GetOrCreateContext(roomId);
    }

    /// <summary>
    /// Сообщение длиннее лимита отклоняется хостом и не попадает в историю
    /// </summary>
    [Fact]
    public async Task ChatTextOverLimitShouldBeRejected()
    {
        // Arrange
        var roomContext = CreateRoomWithLimits(limits => limits.MaxMessageLength = 5);
        roomContext.Participants.AddParticipant(new Participant { Id = selfId, Name = "Хост" });
        var handler = factory.GetHandler(MessageTypeTag.ChatTextMessage);
        var message = new ChatTextMessage
        {
            Content = "очень длинное сообщение",
            SenderId = selfId,
            SenderName = "Хост",
        };

        // Act
        var result = await handler.HandleAsync(message, TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.ErrorMessage.Should().Contain("5");
        roomContext.Messages.GetMessageCount().Should().Be(0);
        factory.HistoryTrim.Verify(t => t.TrimIfNeededAsync(It.IsAny<Guid>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Второе сообщение в пределах таймера медленного режима отклоняется
    /// </summary>
    [Fact]
    public async Task ChatTextInSlowModeShouldBeRejected()
    {
        // Arrange
        var roomContext = CreateRoomWithLimits(limits => limits.SlowModeSeconds = 60);
        roomContext.Participants.AddParticipant(new Participant { Id = selfId, Name = "Хост" });
        var handler = factory.GetHandler(MessageTypeTag.ChatTextMessage);
        var context = TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host);

        // Act
        var firstResult = await handler.HandleAsync(new ChatTextMessage { Content = "1", SenderId = selfId, SenderName = "Хост" }, context);
        var secondResult = await handler.HandleAsync(new ChatTextMessage { Content = "2", SenderId = selfId, SenderName = "Хост" }, context);

        // Assert
        firstResult.ErrorMessage.Should().BeNull();
        roomContext.Messages.GetMessageCount().Should().Be(1);
        secondResult.IsSuccess.Should().BeTrue();
        secondResult.ErrorMessage.Should().Contain("медленный режим");
        roomContext.Messages.GetMessageCount().Should().Be(1);
    }

    /// <summary>
    /// Клиентская сторона не проверяет лимиты — доверяет хосту
    /// </summary>
    [Fact]
    public async Task ChatTextOnClientRoleShouldBypassLimits()
    {
        // Arrange
        var roomContext = CreateRoomWithLimits(limits =>
        {
            limits.MaxMessageLength = 5;
            limits.SlowModeSeconds = 60;
        });
        var senderId = Guid.NewGuid();
        roomContext.Participants.AddParticipant(new Participant { Id = senderId, Name = "Отправитель" });
        var handler = factory.GetHandler(MessageTypeTag.ChatTextMessage);
        var message = new ChatTextMessage { Content = "очень длинное сообщение", SenderId = senderId, SenderName = "Отправитель" };

        // Act
        var result = await handler.HandleAsync(message, TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Client));

        // Assert
        result.ErrorMessage.Should().BeNull();
        roomContext.Messages.GetMessageById(message.Id).Should().BeSameAs(message);
    }

    /// <summary>
    /// После добавления сообщения хост вызывает скашивание истории
    /// </summary>
    [Fact]
    public async Task ChatTextOnHostShouldTriggerHistoryTrim()
    {
        // Arrange
        var roomContext = CreateRoomWithLimits();
        var senderId = Guid.NewGuid();
        roomContext.Participants.AddParticipant(new Participant { Id = senderId, Name = "Отправитель" });
        var handler = factory.GetHandler(MessageTypeTag.ChatTextMessage);
        var message = new ChatTextMessage { Content = "привет", SenderId = senderId, SenderName = "Отправитель" };

        // Act
        await handler.HandleAsync(message, TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        // Assert
        factory.HistoryTrim.Verify(t => t.TrimIfNeededAsync(roomId, message.Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Редактирование в таймере медленного режима отклоняется (общий таймер с отправкой)
    /// </summary>
    [Fact]
    public async Task MessageUpdateInSlowModeShouldBeRejected()
    {
        // Arrange
        var roomContext = CreateRoomWithLimits(limits => limits.SlowModeSeconds = 60);
        var handler = factory.GetHandler(MessageTypeTag.MessageUpdate);
        var editedId = Guid.NewGuid();
        roomContext.Messages.AddMessage(new ChatTextMessage { Id = editedId, Content = "старое", SenderId = selfId, SenderName = "Хост" });
        var context = TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host);

        // Act — первое редактирование занимает общий слот таймера, второе отклоняется
        var firstResult = await handler.HandleAsync(new MessageUpdateMessage
        {
            SenderId = selfId,
            MessageIdToEdit = editedId,
            NewMessage = new ChatTextMessage { Content = "новое", SenderId = selfId, SenderName = "Хост" },
        }, context);
        var secondResult = await handler.HandleAsync(new MessageUpdateMessage
        {
            SenderId = selfId,
            MessageIdToEdit = editedId,
            NewMessage = new ChatTextMessage { Content = "новое 2", SenderId = selfId, SenderName = "Хост" },
        }, context);

        // Assert
        firstResult.ErrorMessage.Should().BeNull();
        secondResult.ErrorMessage.Should().Contain("медленный режим");
    }

    /// <summary>
    /// Редактирование с новым текстом длиннее лимита отклоняется
    /// </summary>
    [Fact]
    public async Task MessageUpdateOverLimitShouldBeRejected()
    {
        // Arrange
        var roomContext = CreateRoomWithLimits(limits => limits.MaxMessageLength = 5);
        var handler = factory.GetHandler(MessageTypeTag.MessageUpdate);
        var editedId = Guid.NewGuid();
        roomContext.Messages.AddMessage(new ChatTextMessage { Id = editedId, Content = "старое", SenderId = selfId, SenderName = "Хост" });

        // Act
        var result = await handler.HandleAsync(new MessageUpdateMessage
        {
            MessageIdToEdit = editedId,
            NewMessage = new ChatTextMessage { Content = "очень длинное новое", SenderId = selfId, SenderName = "Хост" },
        }, TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        // Assert
        result.ErrorMessage.Should().Contain("5");
    }

    /// <summary>
    /// Обновление комнаты хостом применяет новые лимиты к зарегистрированной комнате
    /// </summary>
    [Fact]
    public async Task RoomInfoUpdatedShouldApplyLimits()
    {
        // Arrange
        var roomContext = CreateRoomWithLimits(limits => limits.SlowModeSeconds = 0);
        var handler = factory.GetHandler(MessageTypeTag.RoomInfoUpdated);
        var message = new RoomInfoUpdatedMessage
        {
            Room = new RoomInfo { Id = roomId, Limits = new RoomLimits { SlowModeSeconds = 30 } },
            Endpoints = [],
        };

        // Act
        var result = await handler.HandleAsync(message, TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        // Assert
        factory.RoomStore.GetRoom(roomId).Limits!.SlowModeSeconds.Should().Be(30);
        result.ResultEvent.Should().BeOfType<RoomInfoUpdatedMessageEvent>();
    }
}
