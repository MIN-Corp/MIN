using FluentAssertions;
using MIN.Cli.Commands.System;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Tests.Fixtures;
using MIN.Core.Entities;
using MIN.Core.Identity.Contracts.Interfaces;
using Moq;
using Xunit;

namespace MIN.Cli.Tests.CommandTests.System;

/// <summary>
/// Тесты <see cref="NameCommand"/>
/// </summary>
public class NameCommandTests
{
    private readonly Mock<IIdentityService> identityService = new();
    private readonly FakeConsole console = new();
    private readonly Participant self = new() { Name = "Старое имя" };

    private ICliCommand CreateCommand()
    {
        identityService.Setup(s => s.SelfParticipant).Returns(self);
        return new NameCommand(identityService.Object, console);
    }

    /// <summary>
    /// Имя из нескольких слов должно собираться целиком и сохраняться
    /// </summary>
    [Fact]
    public async Task ExecuteShouldChangeMultiWordName()
    {
        await CreateCommand().ExecuteAsync(["Шахматист", "клуба"], CancellationToken.None);

        self.Name.Should().Be("Шахматист клуба");
        identityService.Verify(s => s.SaveParticipant(self), Times.Once);
        console.Output.Should().Contain("Имя изменено").And.Contain("Шахматист клуба");
    }

    /// <summary>
    /// Пустое имя должно давать ошибку без сохранения
    /// </summary>
    [Fact]
    public async Task ExecuteShouldFailOnEmptyName()
    {
        // Act
        var act = () => CreateCommand().ExecuteAsync([], CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<CliArgsException>().WithMessage("*Ожидается новое имя*");
        self.Name.Should().Be("Старое имя");
        identityService.Verify(s => s.SaveParticipant(It.IsAny<MIN.Core.Entities.Contracts.Interfaces.IParticipantData>()), Times.Never);
    }
}
