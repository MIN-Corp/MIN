using MIN.Cli.Contracts.Interfaces;

namespace MIN.Cli.Commands.System;

/// <summary>
/// Команда просмотра условий использования
/// </summary>
public class TermsCommand : ICliCommand
{
    private readonly IConsole console;
    private readonly ITermsGate termsGate;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="TermsCommand"/>
    /// </summary>
    public TermsCommand(IConsole console, ITermsGate termsGate)
    {
        this.console = console;
        this.termsGate = termsGate;
    }

    string ICliCommand.Name => "terms";

    string ICliCommand.Description => "Показать условия использования и версию принятых";

    string? ICliCommand.Usage => null;

    Task ICliCommand.ExecuteAsync(string[] args, CancellationToken ct)
    {
        termsGate.PrintTerms();
        return Task.CompletedTask;
    }
}
