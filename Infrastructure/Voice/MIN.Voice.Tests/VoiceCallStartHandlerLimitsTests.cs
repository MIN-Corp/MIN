using FluentAssertions;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Enums;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Messaging.Contracts;
using MIN.Core.Stores.Contracts.Enums;
using MIN.Core.Stores.Contracts.Models;
using MIN.Tests.Common;
using MIN.Voice.Events;
using MIN.Voice.Messaging;
using Xunit;

namespace MIN.Voice.Tests;

/// <summary>
/// Тесты запрета звонков в обработчике старта звонка
/// </summary>
public class VoiceCallStartHandlerLimitsTests : IDisposable
{
    private readonly VoiceHandlerTestFactory factory = new();
    private readonly Guid roomId = Guid.NewGuid();
    private readonly Guid selfId = Guid.NewGuid();

    /// <inheritdoc />
    public void Dispose() => factory.Dispose();

    /// <summary>
    /// При запрете звонков запрос отклоняется и подкомната не создаётся
    /// </summary>
    [Fact]
    public async Task HostShouldRejectCallWhenDisabled()
    {
        // Arrange
        var roomContext = CreateHostRoom(limits => limits.CallsAllowed = false);

        // Act
        var result = await factory.GetHandler(MessageTypeTag.VoiceCallStartRequest)
            .HandleAsync(new VoiceCallStartRequestMessage { SenderId = selfId }, TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        // Assert
        result.ErrorMessage.Should().Contain("звонки");
        result.ResultEvent.Should().BeNull();
        roomContext.SubRooms.GetRoomSubRooms().Should().NotContain(x => x.Purpose == SubRoomPurpose.Voice);
    }

    /// <summary>
    /// При разрешённых звонках звонок устанавливается
    /// </summary>
    [Fact]
    public async Task HostShouldStartCallWhenAllowed()
    {
        // Arrange
        var roomContext = CreateHostRoom(limits => limits.CallsAllowed = true);

        // Act
        var result = await factory.GetHandler(MessageTypeTag.VoiceCallStartRequest)
            .HandleAsync(new VoiceCallStartRequestMessage { SenderId = selfId }, TestMessageContext.Create(roomContext, selfId, Guid.NewGuid(), Role.Host));

        // Assert
        result.ErrorMessage.Should().BeNull();
        result.ResultEvent.Should().BeOfType<VoiceCallEstablishedEvent>();
        roomContext.SubRooms.GetRoomSubRooms().Should().Contain(x => x.Purpose == SubRoomPurpose.Voice && x.IsActive);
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
