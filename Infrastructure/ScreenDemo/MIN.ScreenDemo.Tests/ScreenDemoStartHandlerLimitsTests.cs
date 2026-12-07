using FluentAssertions;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Stores.Contracts.Models;
using MIN.ScreenDemo.Messaging;
using MIN.Tests.Common;
using Xunit;

namespace MIN.ScreenDemo.Tests;

/// <summary>
/// Тесты запрета звонков в обработчике старта звонка
/// </summary>
public class ScreenDemoStartHandlerLimitsTests : IDisposable
{
    private readonly ScreenDemoHandlerTestFactory factory = new();
    private readonly Guid roomId = Guid.NewGuid();
    private readonly Guid selfId = Guid.NewGuid();

    /// <inheritdoc />
    public void Dispose() => factory.Dispose();

    /// <summary>
    /// При запрете демонстрации запрос отклоняется до проверки звонка
    /// </summary>
    [Fact]
    public async Task HostShouldRejectDemoWhenDisabled()
    {
        var roomContext = CreateHostRoom(limits => limits.ScreenDemoAllowed = false);
        var result = await factory.GetHandler(MessageTypeTag.ScreenDemoStartRequest)
            .HandleAsync(new ScreenDemoStartRequestMessage { SenderId = selfId }, TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        result.ErrorMessage.Should().Contain("демонстрацию");
    }

    /// <summary>
    /// При запрете звонков демонстрация отклоняется прежней проверкой (звонок нужен)
    /// </summary>
    [Fact]
    public async Task HostShouldRejectDemoWithoutVoiceCall()
    {
        var roomContext = CreateHostRoom(limits => limits.ScreenDemoAllowed = true);
        var result = await factory.GetHandler(MessageTypeTag.ScreenDemoStartRequest)
            .HandleAsync(new ScreenDemoStartRequestMessage { SenderId = selfId }, TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        result.ErrorMessage.Should().Contain("только во время звонка");
    }

    private RoomContext CreateHostRoom(Action<RoomLimits>? setupLimits = null)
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
        var roomContext = factory.RoomFactory.GetOrCreateContext(roomId);
        roomContext.Participants.AddParticipant(new Participant { Id = selfId, Name = "Хост" });
        return roomContext;
    }
}
