using MIN.Cli.Contracts.Interfaces;
using MIN.Helpers.Contracts.Interfaces.SettingsServices;
using MIN.Helpers.Contracts.Texts;

namespace MIN.Cli.Infrastructure.Services;

/// <inheritdoc cref="ITermsGate"/>
public sealed class CliTermsGate : ITermsGate
{
    private readonly IConsole console;
    private readonly ISettingsProvider settingsProvider;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="CliTermsGate"/>
    /// </summary>
    public CliTermsGate(IConsole console, ISettingsProvider settingsProvider)
    {
        this.console = console;
        this.settingsProvider = settingsProvider;
    }

    /// <inheritdoc />
    public void PrintTerms()
    {
        console.WriteLine(TermsConditions.Text);
        console.WriteLine($"Версия условий: {TermsConditions.Version}");
    }

    /// <inheritdoc />
    public async Task<bool> EnsureAcceptedAsync(bool autoAccept, CancellationToken ct)
    {
        var settings = settingsProvider.GetSettings();

        if (settings.AcceptedTermsVersion >= TermsConditions.Version)
        {
            return true;
        }

        if (autoAccept)
        {
            await AcceptAsync(settings);
            return true;
        }

        console.WriteLine("Перед использованием примите условия использования:");
        PrintTerms();
        console.Write("Принимаете условия? (да/нет): ");

        var answer = console.ReadLine()?.Trim().ToLowerInvariant();

        if (answer is not ("y" or "yes" or "д" or "да"))
        {
            console.WriteLine("Без принятия условий использование невозможно. Полный текст: команда `terms`");
            return false;
        }

        await AcceptAsync(settings);
        return true;
    }

    private async Task AcceptAsync(Helpers.Contracts.Models.Settings settings)
    {
        settings.AcceptedTermsVersion = TermsConditions.Version;
        await settingsProvider.SaveSettings(settings);
        console.WriteLine($"Условия приняты (версия {TermsConditions.Version})");
    }
}
