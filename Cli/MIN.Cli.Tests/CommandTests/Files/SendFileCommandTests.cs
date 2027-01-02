using FluentAssertions;
using MIN.Cli.Commands.Files;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Infrastructure.Services;
using MIN.Cli.Tests.Fixtures;
using MIN.Cli.Contracts.Interfaces;
using MIN.FileTransfer.Services.Contracts.Interfaces;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.Files;

/// <summary>
/// Тесты <see cref="SendFileCommand"/>
/// </summary>
public class SendFileCommandTests
{
    private readonly Mock<IChatFileService> chatFileService = new();
    private readonly RoomSelection selection = new();
    private readonly FakeConsole console = new();

    private ICliCommand CreateCommand() => new SendFileCommand(chatFileService.Object, selection, console);

    /// <summary>
    /// Отправка должна передавать путь, имя и подпись
    /// </summary>
    [Fact]
    public async Task ExecuteShouldSendFileFromDisk()
    {
        var roomId = Guid.NewGuid();
        selection.SetRoom(roomId);
        var path = Path.Combine(Path.GetTempPath(), $"min_cli_test_{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(path, "тест");

        try
        {
            await CreateCommand().ExecuteAsync([path, "посмотрите"], CancellationToken.None);

            chatFileService.Verify(s => s.SendFileAsync(
                roomId, "посмотрите", Path.GetFileName(path), path, null, null, It.IsAny<CancellationToken>()), Times.Once);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Отправка без подписи должна использовать пустую строку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldSendWithoutCaption()
    {
        var roomId = Guid.NewGuid();
        selection.SetRoom(roomId);
        var path = Path.Combine(Path.GetTempPath(), $"min_cli_test_{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(path, "тест");

        try
        {
            await CreateCommand().ExecuteAsync([path], CancellationToken.None);

            chatFileService.Verify(s => s.SendFileAsync(
                roomId, string.Empty, Path.GetFileName(path), path, null, null, It.IsAny<CancellationToken>()), Times.Once);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Несуществующий файл должен давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnMissingFile()
    {
        selection.SetRoom(Guid.NewGuid());

        // Act
        var act = () => CreateCommand().ExecuteAsync(["Z:/нет/такого/файла.txt"], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*Файл не найден*");
        chatFileService.Verify(s => s.SendFileAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Отправка без пути должна давать ошибку
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailWithoutPath()
    {
        selection.SetRoom(Guid.NewGuid());

        // Act
        var act = () => CreateCommand().ExecuteAsync([], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*путь*");
    }
}
