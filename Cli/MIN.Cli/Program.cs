using Microsoft.Extensions.DependencyInjection;
using MIN.Cli.Contracts.Interfaces;
using MIN.Cli.Infrastructure.Extensions;
using MIN.Cli.Infrastructure.Services;
using MIN.Common.Core.Contracts.Interfaces;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Helpers.Contracts.Models.Enums;

namespace MIN.Cli;

/// <summary>
/// Точка входа консольного хоста MIN
/// </summary>
internal sealed class Program
{
    /// <summary>
    /// Запустить консольный хост
    /// </summary>
    public static async Task<int> Main(string[] args)
    {
        var services = new ServiceCollection().AddCliServices();
        var provider = services.BuildServiceProvider();

        var logger = provider.GetRequiredService<ILoggerProvider>();
        var lifetime = provider.GetRequiredService<ICliLifetime>();
        var console = provider.GetRequiredService<IConsole>();

        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true; // не даём процессу умереть сразу

            if (lifetime.ReplToken.IsCancellationRequested)
            {
                Environment.Exit(1); // второй Ctrl+C — аварийный выход
            }

            lifetime.RequestExit(); // первый Ctrl+C — просим REPL завершиться
        };

        // DI ленив: резолвим принтер явно, чтобы подписки создались
        // ДО старта сервисов, иначе первые события будут пропущены
        _ = provider.GetRequiredService<ConsoleEventPrinter>();

        var hostedServices = provider.GetServices<IHostedService>()
            .OrderBy(x => x.Priority)
            .ToList();

        foreach (var hostedService in hostedServices)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await hostedService.StartAsync(lifetime.ReplToken);
                }
                catch (Exception ex)
                {
                    logger.Log(ex.Message, LogLevel.Error);
                }
            }, lifetime.ReplToken);
        }

        var startupRunner = provider.GetRequiredService<StartupCommandRunner>();
        await startupRunner.ExecuteAsync(
            Environment.GetEnvironmentVariable("MIN_CLI_STARTUP"),
            lifetime.ReplToken);

        var repl = provider.GetRequiredService<ReplLoop>();
        var exitCode = await repl.RunAsync(lifetime.ReplToken);

        console.WriteLine("Завершение работы...");

        // Токен остановки НЕ связан с токеном REPL: после Ctrl+C сервисы
        // должны успеть сохранить .mr файлы комнат (15с на сервис)
        foreach (var hostedService in hostedServices)
        {
            try
            {
                using var stopCts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                await hostedService.StopAsync(stopCts.Token);
            }
            catch (Exception ex)
            {
                logger.Log($"{hostedService.GetType().Name} failed at stopping: {ex.Message}", LogLevel.Error);
            }
        }

        return exitCode;
    }
}
