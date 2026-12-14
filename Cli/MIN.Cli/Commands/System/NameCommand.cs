using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Contracts.Interfaces;
using MIN.Core.Identity.Contracts.Interfaces;

namespace MIN.Cli.Commands.System;

/// <summary>
/// Команда изменения имени пользователя
/// </summary>
public class NameCommand : ICliCommand
{
    private readonly IIdentityService identityService;
    private readonly IConsole console;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="NameCommand"/>
    /// </summary>
    public NameCommand(IIdentityService identityService, IConsole console)
    {
        this.identityService = identityService;
        this.console = console;
    }

    string ICliCommand.Name => "name";

    string ICliCommand.Description => "Изменить своё имя (видно всем участникам)";

    string ICliCommand.Usage => "<имя>";

    async Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        var name = string.Join(' ', args);

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new CliArgsException("Ожидается новое имя: name <имя>");
        }

        identityService.SelfParticipant.Name = name;
        await identityService.SaveParticipant(identityService.SelfParticipant);
        console.WriteLine($"Имя изменено на \"{name}\"");
    }
}
