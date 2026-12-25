using FluentAssertions;
using MIN.Chat.Events;
using MIN.Chat.Messaging;
using MIN.Cli.Contracts.Enums;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Events;
using MIN.Core.Events.Services;
using MIN.Core.Messaging.RoomRelated.ParticipantRelated;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.FileTransfer.Events;
using MIN.FileTransfer.Messaging;
using MIN.Tests.Common;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.ServiceTests;

/// <summary>
/// Тесты <see cref="ConsoleEventPrinter"/>
/// </summary>
public class ConsoleEventPrinterTests
{
    private readonly TestLoggerProvider logger = new();
    private readonly IEventBus bus;
    private readonly Mock<IRoomStore> roomStore = new();
    private readonly FakeConsole console = new();

    /// <summary>
    /// Создать окружение теста
    /// </summary>
    public ConsoleEventPrinterTests()
    {
        bus = new InMemoryEventBus(logger);
    }

    private ConsoleEventPrinter CreatePrinter() => new(bus, roomStore.Object, console);

    /// <summary>
    /// Зарегистрировать комнату с именем для префикса
    /// </summary>
    private Guid SetupRoom(string name = "cli")
    {
        var roomId = Guid.NewGuid();
        var room = new Room { Name = name };
        var current = room;
        roomStore.Setup(s => s.TryGetRoom(roomId, out current)).Returns(true);
        return roomId;
    }

    /// <summary>
    /// Принтер должен печатать текстовое сообщение с префиксом комнаты
    /// </summary>
    [Fact]
    public async Task PrinterShouldPrintChatTextMessageWithRoomPrefix()
    {
        _ = CreatePrinter();
        var roomId = SetupRoom();

        await bus.PublishAsync(new ChatTextMessageReceivedEvent
        {
            RoomId = roomId,
            Message = new ChatTextMessage { Content = "привет", SenderName = "Боб", Timestamp = new DateTime(2026, 12, 13, 12, 0, 0) },
            Sender = new ParticipantInfo { Name = "Боб" },
        });

        console.Output.Should().Contain("[cli] [12:00] Боб: привет");
    }

    /// <summary>
    /// Событие неизвестной комнаты должно печататься с коротким Id
    /// </summary>
    [Fact]
    public async Task PrinterShouldPrintUnknownRoomAsShortId()
    {
        _ = CreatePrinter();
        var roomId = Guid.NewGuid();

        await bus.PublishAsync(new ChatTextMessageReceivedEvent
        {
            RoomId = roomId,
            Message = new ChatTextMessage { Content = "привет", SenderName = "Боб", Timestamp = new DateTime(2026, 12, 13, 12, 0, 0) },
            Sender = new ParticipantInfo { Name = "Боб" },
        });

        console.Output.Should().Contain($"[{roomId.ToString()[..8]}] [12:00] Боб: привет");
    }

    /// <summary>
    /// Принтер должен печатать вход и выход участника
    /// </summary>
    [Fact]
    public async Task PrinterShouldPrintParticipantJoinAndLeave()
    {
        _ = CreatePrinter();
        var roomId = SetupRoom();

        await bus.PublishAsync(new ParticipantJoinedEvent
        {
            RoomId = roomId,
            Message = new ParticipantJoinedMessage { Participant = new Participant { Name = "Кэрол" } },
        });
        await bus.PublishAsync(new ParticipantLeftEvent
        {
            RoomId = roomId,
            Message = new ParticipantLeftMessage { Participant = new ParticipantInfo { Name = "Кэрол" } },
        });

        console.Output.Should().Contain("Кэрол присоединился").And.Contain("Кэрол покинул комнату");
    }

    /// <summary>
    /// Принтер должен печатать поступление файла
    /// </summary>
    [Fact]
    public async Task PrinterShouldPrintFileMetadata()
    {
        _ = CreatePrinter();
        var roomId = SetupRoom();

        await bus.PublishAsync(new FileMetaDataMessageReceivedEvent
        {
            RoomId = roomId,
            Message = new FileMetadataMessage { FileName = "report.pdf", FileSize = 2048, SenderName = "Дэйв" },
        });

        console.Output.Should().Contain("[cli]").And.Contain("report.pdf").And.Contain("Дэйв").And.Contain("КБ");
    }

    /// <summary>
    /// Глобальные ошибки должны печататься всегда, даже при фильтре без ошибок
    /// </summary>
    [Fact]
    public async Task PrinterShouldAlwaysPrintGlobalErrors()
    {
        var printer = CreatePrinter();
        printer.SetCategories([PrinterCategory.Chat]);

        await bus.PublishAsync(new ErrorOccurredEvent { ErrorMessage = "что-то сломалось" });

        console.Output.Should().Contain("[ошибка] что-то сломалось");
    }

    /// <summary>
    /// Фильтр категорий должен скрывать события прочих категорий
    /// </summary>
    [Fact]
    public async Task PrinterShouldFilterCategories()
    {
        var printer = CreatePrinter();
        printer.SetCategories([PrinterCategory.Chat]);
        var roomId = SetupRoom();

        await bus.PublishAsync(new ParticipantJoinedEvent
        {
            RoomId = roomId,
            Message = new ParticipantJoinedMessage { Participant = new Participant { Name = "Кэрол" } },
        });

        console.Output.Should().NotContain("Кэрол");
    }

    /// <summary>
    /// Фильтр комнаты должен скрывать события других комнат
    /// </summary>
    [Fact]
    public async Task PrinterShouldFilterByRoom()
    {
        var printer = CreatePrinter();
        var roomId = SetupRoom();
        var otherRoomId = Guid.NewGuid();
        printer.SetRoomFilter(otherRoomId);

        await bus.PublishAsync(new ChatTextMessageReceivedEvent
        {
            RoomId = roomId,
            Message = new ChatTextMessage { Content = "не пройдёт", SenderName = "Боб" },
            Sender = new ParticipantInfo { Name = "Боб" },
        });

        console.Output.Should().NotContain("не пройдёт");
    }

    /// <summary>
    /// Глобальные ошибки должны проходить при включённом фильтре комнаты
    /// </summary>
    [Fact]
    public async Task PrinterShouldShowGlobalErrorsDespiteRoomFilter()
    {
        var printer = CreatePrinter();
        printer.SetRoomFilter(Guid.NewGuid());

        await bus.PublishAsync(new ErrorOccurredEvent { ErrorMessage = "глобальная ошибка" });

        console.Output.Should().Contain("[ошибка] глобальная ошибка");
    }

    /// <summary>
    /// Сброс фильтра комнаты должен снова пропускать события
    /// </summary>
    [Fact]
    public async Task PrinterShouldPassEventsAfterRoomFilterReset()
    {
        var printer = CreatePrinter();
        var roomId = SetupRoom();
        printer.SetRoomFilter(Guid.NewGuid());

        await bus.PublishAsync(new ChatTextMessageReceivedEvent
        {
            RoomId = roomId,
            Message = new ChatTextMessage { Content = "первое", SenderName = "Боб" },
            Sender = new ParticipantInfo { Name = "Боб" },
        });

        printer.SetRoomFilter(null);

        await bus.PublishAsync(new ChatTextMessageReceivedEvent
        {
            RoomId = roomId,
            Message = new ChatTextMessage { Content = "второе", SenderName = "Боб" },
            Sender = new ParticipantInfo { Name = "Боб" },
        });

        console.Output.Should().NotContain("первое").And.Contain("второе");
    }

    /// <summary>
    /// Флуд событий одной категории должен подавляться после лимита с суммарным уведомлением
    /// </summary>
    [Fact]
    public async Task FloodShouldBeCoalescedWithSuppressionNotice()
    {
        // Arrange
        _ = CreatePrinter();
        var roomId = SetupRoom();

        // Act
        for (var i = 0; i < 30; i++)
        {
            await bus.PublishAsync(new ChatTextMessageReceivedEvent
            {
                RoomId = roomId,
                Message = new ChatTextMessage { Content = $"флуд {i}", SenderName = "Боб", Timestamp = new DateTime(2026, 12, 13, 12, 0, 0) },
                Sender = new ParticipantInfo { Name = "Боб" },
            });
        }

        // Assert — в первом окне напечатаны только первые 20 строк, без уведомления
        console.Output.Split('\n').Count(line => line.Contains("флуд")).Should().Be(20);
        console.Output.Should().NotContain("подавлено");

        // Act — после окна следующее событие сначала выводит суммарное уведомление, затем печатается само
        await Task.Delay(1100);
        await bus.PublishAsync(new ChatTextMessageReceivedEvent
        {
            RoomId = roomId,
            Message = new ChatTextMessage { Content = "после окна", SenderName = "Боб", Timestamp = new DateTime(2026, 12, 13, 12, 0, 0) },
            Sender = new ParticipantInfo { Name = "Боб" },
        });

        // Assert
        console.Output.Should().Contain("+10 событий подавлено");
        console.Output.Should().Contain("после окна");
    }

    /// <summary>
    /// Ошибки не должны подавляться даже при спаме
    /// </summary>
    [Fact]
    public async Task ErrorsShouldNeverBeSuppressed()
    {
        // Arrange
        _ = CreatePrinter();

        // Act
        for (var i = 0; i < 30; i++)
        {
            await bus.PublishAsync(new ErrorOccurredEvent { RoomId = Guid.NewGuid(), ErrorMessage = $"ошибка {i}" });
        }

        // Assert
        console.Output.Split('\n').Count(line => line.Contains("ошибка")).Should().Be(30);
    }

    /// <summary>
    /// Принтер должен сообщать о недоступности комнаты
    /// </summary>
    [Fact]
    public async Task PrinterShouldPrintRoomWentOffline()
    {
        _ = CreatePrinter();
        var roomId = SetupRoom();

        await bus.PublishAsync(new RoomWentOfflineEvent { RoomId = roomId, Reason = "потеря связи" });

        console.Output.Should().Contain("[cli] комната недоступна: потеря связи");
    }
}
