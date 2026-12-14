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
using MIN.FileTransfer.Events;
using MIN.FileTransfer.Messaging;
using MIN.Tests.Common;
using Xunit;

namespace MIN.Cli.Tests.ServiceTests;

/// <summary>
/// Тесты <see cref="ConsoleEventPrinter"/>
/// </summary>
public class ConsoleEventPrinterTests
{
    private readonly TestLoggerProvider logger = new();
    private readonly IEventBus bus;
    private readonly FakeConsole console = new();

    /// <summary>
    /// Создать окружение теста
    /// </summary>
    public ConsoleEventPrinterTests()
    {
        bus = new InMemoryEventBus(logger);
    }

    /// <summary>
    /// Принтер должен печатать текстовое сообщение
    /// </summary>
    [Fact]
    public async Task PrinterShouldPrintChatTextMessage()
    {
        _ = new ConsoleEventPrinter(bus, console);

        await bus.PublishAsync(new ChatTextMessageReceivedEvent
        {
            RoomId = Guid.NewGuid(),
            Message = new ChatTextMessage { Content = "привет", SenderName = "Боб" },
            Sender = new ParticipantInfo { Name = "Боб" },
        });

        console.Output.Should().Contain("Боб: привет");
    }

    /// <summary>
    /// Принтер должен печатать вход и выход участника
    /// </summary>
    [Fact]
    public async Task PrinterShouldPrintParticipantJoinAndLeave()
    {
        _ = new ConsoleEventPrinter(bus, console);
        var roomId = Guid.NewGuid();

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
        _ = new ConsoleEventPrinter(bus, console);

        await bus.PublishAsync(new FileMetaDataMessageReceivedEvent
        {
            RoomId = Guid.NewGuid(),
            Message = new FileMetadataMessage { FileName = "report.pdf", FileSize = 2048, SenderName = "Дэйв" },
        });

        console.Output.Should().Contain("report.pdf").And.Contain("Дэйв").And.Contain("2,0 КБ");
    }

    /// <summary>
    /// Ошибки должны печататься даже при фильтре без ошибок
    /// </summary>
    [Fact]
    public async Task PrinterShouldAlwaysPrintErrors()
    {
        var printer = new ConsoleEventPrinter(bus, console);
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
        var printer = new ConsoleEventPrinter(bus, console);
        printer.SetCategories([PrinterCategory.Chat]);
        var roomId = Guid.NewGuid();

        await bus.PublishAsync(new ParticipantJoinedEvent
        {
            RoomId = roomId,
            Message = new ParticipantJoinedMessage { Participant = new Participant { Name = "Кэрол" } },
        });

        console.Output.Should().NotContain("Кэрол");
    }
}
