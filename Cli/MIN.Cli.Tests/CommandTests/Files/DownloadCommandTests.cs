using FluentAssertions;
using MIN.Cli.Commands.Files;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Models;
using MIN.FileTransfer.Messaging;
using MIN.Cli.Contracts.Interfaces;
using MIN.Core.Stores.Contracts.Registries.Interfaces;
using MIN.FileTransfer.Services.Contracts.Interfaces;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Files;

/// <summary>
/// Тесты <see cref="DownloadCommand"/>
/// </summary>
public class DownloadCommandTests
{
    private readonly Mock<IChatFileService> chatFileService = new();
    private readonly Mock<IRoomFactory> roomFactory = new();
    private readonly RoomSelection selection = new();
    private readonly FakeConsole console = new();

    private ICliCommand CreateCommand() => new DownloadCommand(chatFileService.Object, roomFactory.Object, selection, console);

    private FileMetadataMessage SetupRoomWithFile(string fileName = "report.pdf", string? filePath = null)
    {
        var roomId = Guid.NewGuid();
        selection.SetRoom(roomId);
        var file = new FileMetadataMessage { FileName = fileName, FileSize = 2048, SenderName = "Боб", FilePath = filePath };
        var messageStore = new Mock<IMessageStore>();
        messageStore.Setup(s => s.GetHistory(null, null)).Returns([file]);
        var services = new Mock<IServiceProvider>();
        services.Setup(sp => sp.GetService(typeof(IMessageStore))).Returns(messageStore.Object);
        services.Setup(sp => sp.GetService(typeof(IParticipantStore))).Returns(Mock.Of<IParticipantStore>());
        services.Setup(sp => sp.GetService(typeof(IParticipantConnectionRegistry))).Returns(Mock.Of<IParticipantConnectionRegistry>());
        services.Setup(sp => sp.GetService(typeof(ISubRoomManager))).Returns(Mock.Of<ISubRoomManager>());
        roomFactory.Setup(f => f.GetOrCreateContext(roomId)).Returns(new RoomContext(roomId, services.Object));
        return file;
    }

    /// <summary>
    /// Скачивание должно запрашиваться по номеру
    /// </summary>
    [Fact]
    public async Task ExecuteShouldRequestDownloadByIndex()
    {
        var file = SetupRoomWithFile();

        await CreateCommand().ExecuteAsync(["1"], CancellationToken.None);

        chatFileService.Verify(s => s.RequestFileDownloadAsync(It.IsAny<Guid>(), It.Is<FileMetadataMessage>(f => f.Id == file.Id), It.IsAny<CancellationToken>()), Times.Once);
        console.Output.Should().Contain("Загрузка").And.Contain("report.pdf");
    }

    /// <summary>
    /// Локально сохранённый файл не должен запрашиваться повторно
    /// </summary>
    [Fact]
    public async Task ExecuteShouldSkipAlreadyStoredFile()
    {
        SetupRoomWithFile(filePath: "/data/files/report.pdf");

        await CreateCommand().ExecuteAsync(["1"], CancellationToken.None);

        chatFileService.Verify(s => s.RequestFileDownloadAsync(It.IsAny<Guid>(), It.IsAny<FileMetadataMessage>(), It.IsAny<CancellationToken>()), Times.Never);
        console.Output.Should().Contain("уже сохранён");
    }

    /// <summary>
    /// Неизвестный файл должен давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnUnknownFile()
    {
        SetupRoomWithFile();

        // Act
        var act = () => CreateCommand().ExecuteAsync(["Ghost"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*Файл не найден*");
        chatFileService.Verify(s => s.RequestFileDownloadAsync(It.IsAny<Guid>(), It.IsAny<FileMetadataMessage>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Без выбранной комнаты скачивание не выполняется
    /// </summary>
    [Fact]
    public async Task ExecuteShouldHintWhenNoRoomSelected()
    {
        await CreateCommand().ExecuteAsync(["1"], CancellationToken.None);

        roomFactory.Verify(f => f.GetOrCreateContext(It.IsAny<Guid>()), Times.Never);
        console.Output.Should().Contain("Комната не выбрана");
    }
}
