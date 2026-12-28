using System.Text.Json;
using MIN.Helpers.Contracts.Helpers;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Helpers.Contracts.Interfaces.SettingsServices;
using MIN.Helpers.Contracts.Models;

namespace MIN.Helpers.Services;

/// <inheritdoc cref="ISettingsStorage"/>
public sealed class FileSystemSettingsStorage : ISettingsStorage
{
    /// <summary>
    /// Версия файла настроек (менять всякий раз как меняется <see cref="Settings"/>
    /// </summary>
    private const int FileStoreVersion = 1;

    private readonly string settingsPath;
    private readonly SchemaFileStore schemaFileStore;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="FileSystemSettingsStorage"/>
    /// </summary>
    public FileSystemSettingsStorage(IAppDataProvider appDataProvider, ILoggerProvider logger)
    {
        var directory = Directory.CreateDirectory(Path.Combine(appDataProvider.SharedDirectory, "settings")).FullName;
        settingsPath = Path.Combine(directory, "settings.json");
        var jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };
        schemaFileStore = new SchemaFileStore(FileStoreVersion, jsonOptions, logger);
    }

    Settings ISettingsStorage.Load()
        => schemaFileStore.LoadOrCreate(settingsPath, () => new Settings());

    Task ISettingsStorage.Save(Settings settings)
        => schemaFileStore.SaveAsync(settingsPath, settings);
}
