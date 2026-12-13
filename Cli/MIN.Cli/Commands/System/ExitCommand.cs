using MIN.Cli.Contracts.Interfaces;

namespace MIN.Cli.Commands.System;

/// <summary>
/// Команда завершения работы консольного хоста
/// </summary>
public class ExitCommand : ICliCommand
{
    private readonly ICliLifetime lifetime;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ExitCommand"/>
    /// </summary>
    public ExitCommand(ICliLifetime lifetime)
    {
        this.lifetime = lifetime;
    }

    string ICliCommand.Name => "exit";

    string ICliCommand.Description => "Завершить работу хоста";

    string? ICliCommand.Usage => null;

    Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        lifetime.RequestExit();
        return Task.CompletedTask;
    }
}
