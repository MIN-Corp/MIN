using Microsoft.Extensions.DependencyInjection;
using MIN.Common.Mvc;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Helpers.Updates.Contracts.Constants;
using MIN.Helpers.Updates.Contracts.Interfaces;
using MIN.Helpers.Updates.Contracts.Models;
using MIN.Helpers.Updates.GitHub;
using MIN.Helpers.Updates.Velopack.Interfaces;
using MIN.Helpers.Updates.Velopack.Services;
using System.Net.Http.Headers;

namespace MIN.Helpers.Updates.DI;

/// <summary>
/// Модуль регистрации зависимостей для обновлений
/// </summary>
public class UpdatesModule : Module
{
    /// <inheritdoc />
    protected override void Load(IServiceCollection services)
    {
        services.AddSingleton(sp =>
        {
            var version = sp.GetRequiredService<IVersionProvider>().Version;
            return new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(UpdatesConstants.HttpTimeoutSeconds),
                DefaultRequestHeaders =
                {
                    UserAgent = { new ProductInfoHeaderValue(UpdatesConstants.UserAgentProduct, version.ToString(3)) }
                }
            };
        });
        services.AddSingleton<IReleaseNotesProvider, GitHubReleaseNotesProvider>();
        services.AddSingleton<IUpdateManagerFactory, UpdateManagerFactory>();
        services.AddSingleton<IUpdateService>(provider => new VelopackUpdateService(
            new GitHubUpdateSourceConfig(UpdatesConstants.GitHubOwner, UpdatesConstants.GitHubRepo),
            provider.GetRequiredService<IUpdateManagerFactory>(),
            provider.GetRequiredService<IReleaseNotesProvider>(),
            provider.GetRequiredService<ILoggerProvider>()));
    }
}
