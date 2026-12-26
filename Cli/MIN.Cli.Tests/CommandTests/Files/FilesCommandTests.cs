using FluentAssertions;
using MIN.Cli.Commands.Files;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Core.Messaging.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Models;
using MIN.FileTransfer.Messaging;
using MIN.Chat.Messaging;
using MIN.Cli.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Registries.Interfaces;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Files;

/// <summary>
/// Тесты <see cref="FilesCommand"/>
/// </summary>
public class FilesCommandTests
{
    private readonly Mock<IRoomFactory> roomFactory = new();
    private readonly RoomSelection selection = new();
    private readonly FakeConsole console = new();

    private ICliCommand CreateCommand() => new FilesCommand(roomFactory.Object, selection, console);

    private void SetupContext(Guid roomId, params IMessage[] messages)
    {
        var messageStore = new Mock<IMessageStore>();
        messageStore.Setup(s => s.GetHistory(null, null)).Returns(messages);
        var services = new Mock<IServiceProvider>();
        services.Setup(sp => sp.GetService(typeof(IMessageStore))).Returns(messageStore.Object);
        services.Setup(sp => sp.GetService(typeof(IParticipantStore))).Returns(Mock.Of<IParticipantStore>());
        services.Setup(sp => sp.GetService(typeof(IParticipantConnectionRegistry))).Returns(Mock.Of<IParticipantConnectionRegistry>());
        services.Setup(sp => sp.GetService(typeof(ISubRoomManager))).Returns(Mock.Of<ISubRoomManager>());
        roomFactory.Setup(f => f.GetOrCreateContext(roomId)).Returns(new RoomContext(roomId, services.Object));
    }

    private static FileMetadataMessage File(string name, long size = 1024, string sender = "Боб")
        => new() { FileName = name, FileSize = size, SenderName = sender, Timestamp = new DateTime(2026, 12, 14, 12, 0, 0) };

    /// <summary>
    /// Список должен печатать файлы с размером и отправителем
    /// </summary>
    [Fact]
    public async Task ExecuteShouldListFiles()
    {
        var roomId = Guid.NewGuid();
        selection.SetRoom(roomId);
        SetupContext(roomId, File("report.pdf", 2048), new ChatTextMessage());

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        console.Output.Should().Contain("1. report.pdf").And.Contain("2,0 КБ").And.Contain("Боб");
        console.Output.Should().NotContain("2. ");
    }

    /// <summary>
    /// Локально сохранённый файл должен быть помечен
    /// </summary>
    [Fact]
    public async Task ExecuteShouldMarkLocallyStoredFile()
    {
        var roomId = Guid.NewGuid();
        selection.SetRoom(roomId);
        SetupContext(roomId, new FileMetadataMessage { FileName = "report.pdf", FilePath = "/data/files/report.pdf" });

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        console.Output.Should().Contain("локально: /data/files/report.pdf");
    }

    /// <summary>
    /// Пустой список должен сообщаться
    /// </summary>
    [Fact]
    public async Task ExecuteShouldShowEmptyMessage()
    {
        var roomId = Guid.NewGuid();
        selection.SetRoom(roomId);
        SetupContext(roomId, new ChatTextMessage());

        await CreateCommand().ExecuteAsync([], CancellationToken.None);

        console.Output.Should().Contain("Файлов в комнате нет");
    }

    /// <summary>
    /// Разрешение должно работать по номеру
    /// </summary>
    [Fact]
    public void ResolveFileShouldReturnByIndex()
    {
        var files = new List<FileMetadataMessage> { File("a.pdf"), File("b.pdf") };

        FilesCommand.ResolveFile(files, "2").FileName.Should().Be("b.pdf");
    }

    /// <summary>
    /// Разрешение должно работать по имени без учёта регистра
    /// </summary>
    [Fact]
    public void ResolveFileShouldReturnByNameCaseInsensitive()
    {
        var files = new List<FileMetadataMessage> { File("report.pdf") };

        FilesCommand.ResolveFile(files, "REPORT.PDF").FileName.Should().Be("report.pdf");
    }

    /// <summary>
    /// Неоднозначное имя должно давать ошибку
    /// </summary>
    [Fact]
    public void ResolveFileShouldFailOnAmbiguousName()
    {
        var files = new List<FileMetadataMessage> { File("data.zip"), File("Data.zip") };

        var act = () => FilesCommand.ResolveFile(files, "data.zip");

        act.Should().Throw<CliArgsException>().WithMessage("*Неоднозначное имя файла*");
    }

    /// <summary>
    /// Неизвестный файл должен давать ошибку
    /// </summary>
    [Fact]
    public void ResolveFileShouldFailOnUnknownTarget()
    {
        var files = new List<FileMetadataMessage> { File("a.pdf") };

        var act = () => FilesCommand.ResolveFile(files, "Ghost");

        act.Should().Throw<CliArgsException>().WithMessage("*Файл не найден*");
    }
}
