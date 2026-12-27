using FluentAssertions;
using MIN.Cli.Commands.Hosting;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Core.Entities;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Contracts.Models;
using MIN.Core.Events.Events;
using MIN.Core.Events.Services;
using MIN.Core.Handlers.Contracts.Constants;
using MIN.Core.Services.Contracts.Exceptions;
using MIN.Core.Services.Contracts.Interfaces.Lifecycle;
using MIN.Core.Services.Contracts.Models;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Transport.Contracts.Interfaces;
using MIN.Core.Transport.TcpSockets.Models;
using MIN.Tests.Common;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Hosting;

/// <summary>
/// Тесты <see cref="ConnectCommand"/>
/// </summary>
public class ConnectCommandTests
{
    private readonly CommandFixture fixture = new();
    private readonly TestLoggerProvider logger = new();
    private readonly IEventBus bus;
    private readonly Mock<IRoomLifecycleManager> lifecycle = new();
    private readonly RoomJoinService joinService;
    private int step;
    private Guid connectRoomId;

    /// <summary>
    /// Создать окружение теста
    /// </summary>
    public ConnectCommandTests()
    {
        bus = new InMemoryEventBus(logger);
        joinService = new RoomJoinService(lifecycle.Object, bus, TimeSpan.FromMilliseconds(200));
    }

    private ICliCommand CreateCommand(IConsole? customConsole = null) =>
        new ConnectCommand(joinService,
            fixture.RoomStore.Object,
            fixture.RoomFactory.Object,
            fixture.Selection,
            customConsole ?? fixture.Console,
            fixture.TermsGate.Object,
            fixture.Identity.Object,
            lifecycle.Object,
            fixture.Registry.Object,
            fixture.RulesStore.Object);

    /// <summary>
    /// Комната с фиксированным идентификатором
    /// </summary>
    private static Room RoomWithId(Guid roomId, string name = "cli", string? rules = null) =>
        new(new RoomInfo { Id = roomId, Name = name, Rules = rules })
        {
            HostParticipant = new ParticipantInfo { Id = Guid.NewGuid(), Name = "Хост" },
        };

    /// <summary>
    /// Комната, хостом которой является локальный участник
    /// </summary>
    private Room HostedRoomWithId(Guid roomId, string name = "cli", string? rules = null) =>
        new(new RoomInfo { Id = roomId, Name = name, Rules = rules })
        {
            HostParticipant = new ParticipantInfo { Id = fixture.Self.Id, Name = "Хост" },
        };

    /// <summary>
    /// Настроить шаги ConnectAsync; событие шага публикуется с задержкой,
    /// чтобы сервис успел прочитать RoomId из результата подключения
    /// </summary>
    private void SetupConnectSteps(params (Exception? Failure, Func<BaseEvent>? Event)[] steps)
    {
        lifecycle
            .Setup(s => s.ConnectAsync(It.IsAny<IEndpoint>(), It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .Returns((IEndpoint _, Guid? _, string? _, CancellationToken ct) =>
            {
                var current = steps[step++];
                _ = Task.Run(async () =>
                {
                    await Task.Delay(50, ct);
                    if (current.Event is not null)
                    {
                        await bus.PublishAsync(current.Event(), ct);
                    }
                }, ct);
                return current.Failure is null
                    ? Task.FromResult(new ConnectionResult(connectRoomId, Guid.NewGuid()))
                    : Task.FromException<ConnectionResult>(current.Failure);
            });
    }

    /// <summary>
    /// Событие неверного пароля
    /// </summary>
    private static Func<BaseEvent> WrongPasswordEvent(Guid roomId) => () => new ErrorOccurredEvent
    {
        RoomId = roomId,
        NeedToDisconnect = true,
        ErrorMessage = RoomPasswordConstants.WrongPasswordMessage,
    };

    /// <summary>
    /// Подключение по адресу должно печатать комнату и выбирать её
    /// </summary>
    [Fact]
    public async Task ExecuteShouldConnectByAddressAndSelectRoom()
    {
        connectRoomId = Guid.NewGuid();
        var room = RoomWithId(connectRoomId);
        SetupConnectSteps((null, () => new RoomStateChangedEvent { Room = room }));

        await CreateCommand().ExecuteAsync(["127.0.0.1:5550"], CancellationToken.None);

        lifecycle.Verify(s => s.ConnectAsync(
            It.Is<IEndpoint>(e => e.GetAddress() == "127.0.0.1:5550"),
            null,
            null,
            It.IsAny<CancellationToken>()), Times.Once);
        fixture.Selection.CurrentRoomId.Should().Be(connectRoomId);
        fixture.Console.Output.Should().Contain("[ok] Подключено к комнате \"cli\"");
    }

    /// <summary>
    /// Отклонённый пароль должен запрашиваться повторно
    /// </summary>
    [Fact]
    public async Task ExecuteShouldPromptPasswordOnRejection()
    {
        connectRoomId = Guid.NewGuid();
        var room = RoomWithId(connectRoomId);
        SetupConnectSteps(
            (null, WrongPasswordEvent(connectRoomId)),
            (null, () => new RoomStateChangedEvent { Room = room }));
        var console = new FakeConsole("пароль");

        await CreateCommand(console).ExecuteAsync(["127.0.0.1:5550", "--password", "нет"], CancellationToken.None);

        lifecycle.Verify(s => s.ConnectAsync(It.IsAny<IEndpoint>(), It.IsAny<Guid?>(), "нет", It.IsAny<CancellationToken>()), Times.Once);
        lifecycle.Verify(s => s.ConnectAsync(It.IsAny<IEndpoint>(), It.IsAny<Guid?>(), "пароль", It.IsAny<CancellationToken>()), Times.Once);
        console.Output.Should().Contain("Введите пароль");
        fixture.Selection.CurrentRoomId.Should().Be(connectRoomId);
    }

    /// <summary>
    /// После трёх неверных паролей подключение должно прекращаться
    /// </summary>
    [Fact]
    public async Task ExecuteShouldStopAfterThreePasswordAttempts()
    {
        connectRoomId = Guid.NewGuid();
        SetupConnectSteps(
            (null, WrongPasswordEvent(connectRoomId)),
            (null, WrongPasswordEvent(connectRoomId)),
            (null, WrongPasswordEvent(connectRoomId)));
        var console = new FakeConsole("1", "2");

        await CreateCommand(console).ExecuteAsync(["127.0.0.1:5550"], CancellationToken.None);

        lifecycle.Verify(s => s.ConnectAsync(It.IsAny<IEndpoint>(), It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Exactly(3));
        console.Output.Should().Contain("Превышено число попыток");
        fixture.Selection.CurrentRoomId.Should().BeNull();
    }

    /// <summary>
    /// Подтверждённая смена комнаты должна подключаться к фактической
    /// </summary>
    [Fact]
    public async Task ExecuteShouldJoinNewOnConfirmedMismatch()
    {
        var actualRoomId = Guid.NewGuid();
        var actualRoomInfo = new RoomInfo { Id = actualRoomId, Name = "Другая" };
        var expectedRoomId = Guid.NewGuid();
        connectRoomId = actualRoomId;
        SetupConnectSteps(
            (new RoomIdentityMismatchException(Guid.NewGuid(), expectedRoomId, false, actualRoomInfo), null),
            (null, () => new RoomStateChangedEvent { Room = RoomWithId(actualRoomId, "Другая") }));
        var console = new FakeConsole("y");

        await CreateCommand(console).ExecuteAsync(["127.0.0.1:5550"], CancellationToken.None);

        lifecycle.Verify(s => s.ConnectAsync(It.IsAny<IEndpoint>(), It.Is<Guid?>(id => id == null), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once);
        lifecycle.Verify(s => s.ConnectAsync(It.IsAny<IEndpoint>(), actualRoomId, null, It.IsAny<CancellationToken>()), Times.Once);
        fixture.Selection.CurrentRoomId.Should().Be(actualRoomId);
        console.Output.Should().Contain("отличается от ожидаемой");
    }

    /// <summary>
    /// Отказ от смены комнаты должен прекращать подключение
    /// </summary>
    [Fact]
    public async Task ExecuteShouldCancelOnMismatchDeclined()
    {
        var actualRoomInfo = new RoomInfo { Id = Guid.NewGuid(), Name = "Другая" };
        lifecycle
            .Setup(s => s.ConnectAsync(It.IsAny<IEndpoint>(), It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RoomIdentityMismatchException(Guid.NewGuid(), Guid.NewGuid(), false, actualRoomInfo));
        var console = new FakeConsole("n");

        await CreateCommand(console).ExecuteAsync(["127.0.0.1:5550"], CancellationToken.None);

        lifecycle.Verify(s => s.ConnectAsync(It.IsAny<IEndpoint>(), It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once);
        fixture.Selection.CurrentRoomId.Should().BeNull();
    }

    /// <summary>
    /// Некорректная цель без сохранённых комнат должна давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnUnparseableTarget()
    {
        fixture.RoomStore.Setup(s => s.GetAllRooms()).Returns([]);

        // Act
        var act = () => CreateCommand().ExecuteAsync(["not-an-address"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*Комнат нет*");
    }

    /// <summary>
    /// Переподключение по номеру комнаты должно использовать сохранённый адрес
    /// </summary>
    [Fact]
    public async Task ExecuteShouldReconnectByRoomIndex()
    {
        var room = RoomWithId(Guid.NewGuid());
        room.ConnectionAddresses = [new TcpEndpoint { IpAddress = "127.0.0.1", Port = 7000 }];
        fixture.SetupRooms(room);
        connectRoomId = room.Id;
        SetupConnectSteps((null, () => new RoomStateChangedEvent { Room = room }));

        await CreateCommand().ExecuteAsync(["1"], CancellationToken.None);

        lifecycle.Verify(s => s.ConnectAsync(
            It.Is<IEndpoint>(e => e.GetAddress() == "127.0.0.1:7000"),
            room.Id,
            It.IsAny<string?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Комната без сохранённых адресов должна требовать явный ip:port
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHintWhenNoSavedAddresses()
    {
        var room = RoomWithId(Guid.NewGuid());
        room.ConnectionAddresses = [];
        fixture.SetupRooms(room);

        await CreateCommand().ExecuteAsync(["1"], CancellationToken.None);

        lifecycle.Verify(s => s.ConnectAsync(It.IsAny<IEndpoint>(), It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
        fixture.Console.Output.Should().Contain("нет сохранённых адресов");
    }

        /// <summary>
    /// Без принятых условий подключение не выполняется
    /// </summary>
    [Fact]
    public async Task ExecuteShouldNotConnectWhenTermsDeclined()
    {
        // Arrange
        fixture.TermsGate.Setup(s => s.EnsureAcceptedAsync(It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        connectRoomId = Guid.NewGuid();

        // Act
        await CreateCommand().ExecuteAsync(["127.0.0.1:5550"], CancellationToken.None);

        // Assert
        lifecycle.Verify(s => s.ConnectAsync(It.IsAny<IEndpoint>(), It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
        fixture.Selection.CurrentRoomId.Should().BeNull();
    }

    /// <summary>
    /// Флаг --accept-terms должен передаваться гейту
    /// </summary>
    [Fact]
    public async Task ExecuteShouldPassAcceptTermsFlagToGate()
    {
        // Arrange
        connectRoomId = Guid.NewGuid();
        SetupConnectSteps((null, () => new RoomStateChangedEvent { Room = RoomWithId(connectRoomId) }));

        // Act
        await CreateCommand().ExecuteAsync(["127.0.0.1:5550", "--accept-terms"], CancellationToken.None);

        // Assert
        fixture.TermsGate.Verify(s => s.EnsureAcceptedAsync(true, It.IsAny<CancellationToken>()), Times.Once);
        fixture.Selection.CurrentRoomId.Should().Be(connectRoomId);
    }

    /// <summary>
    /// Правила не заданы — вход без вопроса
    /// </summary>
    [Fact]
    public async Task ExecuteShouldSkipRulesPromptWhenAbsent()
    {
        // Arrange
        connectRoomId = Guid.NewGuid();
        SetupConnectSteps((null, () => new RoomStateChangedEvent { Room = RoomWithId(connectRoomId) }));
        var console = new FakeConsole();

        // Act
        await CreateCommand(console).ExecuteAsync(["127.0.0.1:5550"], CancellationToken.None);

        // Assert
        console.Output.Should().NotContain("Принимаете правила");
        fixture.RulesStore.Verify(s => s.Accept(It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        fixture.Selection.CurrentRoomId.Should().Be(connectRoomId);
    }

    /// <summary>
    /// Правила заданы — показываются, согласие сохраняется в хранилище
    /// </summary>
    [Fact]
    public async Task ExecuteShouldPromptRulesOnJoinAndAccept()
    {
        // Arrange
        connectRoomId = Guid.NewGuid();
        var room = RoomWithId(connectRoomId, rules: "Не спамить");
        SetupConnectSteps((null, () => new RoomStateChangedEvent { Room = room }));
        var console = new FakeConsole("да");

        // Act
        await CreateCommand(console).ExecuteAsync(["127.0.0.1:5550"], CancellationToken.None);

        // Assert
        console.Output.Should().Contain("Правила комнаты \"cli\"");
        console.Output.Should().Contain("Не спамить");
        console.Output.Should().Contain("[ok] Подключено");
        fixture.RulesStore.Verify(s => s.Accept(room.Id, IRoomRulesAcceptanceStore.ComputeHash("Не спамить")), Times.Once);
        fixture.Selection.CurrentRoomId.Should().Be(connectRoomId);
    }

    /// <summary>
    /// Отклонённые правила — подключение разрывается
    /// </summary>
    [Fact]
    public async Task ExecuteShouldLeaveRoomWhenRulesDeclined()
    {
        // Arrange
        connectRoomId = Guid.NewGuid();
        var room = RoomWithId(connectRoomId, rules: "Не спамить");
        SetupConnectSteps((null, () => new RoomStateChangedEvent { Room = room }));
        var console = new FakeConsole("нет");

        // Act
        await CreateCommand(console).ExecuteAsync(["127.0.0.1:5550"], CancellationToken.None);

        // Assert
        lifecycle.Verify(s => s.DisconnectAsync(room.Id, It.IsAny<Guid>()), Times.Once);
        console.Output.Should().Contain("правила не приняты");
        console.Output.Should().NotContain("[ok] Подключено");
        fixture.RulesStore.Verify(s => s.Accept(It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        fixture.Selection.CurrentRoomId.Should().BeNull();
    }

    /// <summary>
    /// Уже принятые правила — без повторного вопроса
    /// </summary>
    [Fact]
    public async Task ExecuteShouldSkipRulesPromptWhenAccepted()
    {
        // Arrange
        connectRoomId = Guid.NewGuid();
        var room = RoomWithId(connectRoomId, rules: "Не спамить");
        SetupConnectSteps((null, () => new RoomStateChangedEvent { Room = room }));
        fixture.RulesStore.Setup(s => s.IsAccepted(room.Id, IRoomRulesAcceptanceStore.ComputeHash("Не спамить")))
            .Returns(true);
        var console = new FakeConsole();

        // Act
        await CreateCommand(console).ExecuteAsync(["127.0.0.1:5550"], CancellationToken.None);

        // Assert
        console.Output.Should().NotContain("Принимаете правила");
        console.Output.Should().Contain("[ok] Подключено");
        fixture.RulesStore.Verify(s => s.Accept(It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        fixture.Selection.CurrentRoomId.Should().Be(connectRoomId);
    }

    /// <summary>
    /// Своей комнате правила не показываются
    /// </summary>
    [Fact]
    public async Task ExecuteShouldSkipRulesPromptForHost()
    {
        // Arrange
        connectRoomId = Guid.NewGuid();
        var room = HostedRoomWithId(connectRoomId, rules: "Не спамить");
        SetupConnectSteps((null, () => new RoomStateChangedEvent { Room = room }));
        var console = new FakeConsole();

        // Act
        await CreateCommand(console).ExecuteAsync(["127.0.0.1:5550"], CancellationToken.None);

        // Assert
        console.Output.Should().NotContain("Принимаете правила");
        fixture.Selection.CurrentRoomId.Should().Be(connectRoomId);
    }
}
