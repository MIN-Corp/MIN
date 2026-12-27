using System.Text.Json;
using MIN.Core.Stores.Contracts.Interfaces;
using MIN.Helpers.Contracts.Helpers;
using MIN.Helpers.Contracts.Interfaces;

namespace MIN.Core.Stores.Services;

/// <inheritdoc cref="IRoomRulesAcceptanceStore"/>
public sealed class RoomRulesAcceptanceStore : IRoomRulesAcceptanceStore
{
    private const int SchemaVersion = 1;

    private readonly string storePath;
    private readonly SchemaFileStore schemaFileStore;
    private readonly object syncRoot = new();

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="RoomRulesAcceptanceStore"/>
    /// </summary>
    public RoomRulesAcceptanceStore(IAppDataProvider appDataProvider, ILoggerProvider logger)
    {
        var directory = Directory.CreateDirectory(Path.Combine(appDataProvider.SharedDirectory, "rules-acceptances")).FullName;
        storePath = Path.Combine(directory, "acceptances.json");

        var jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };
        schemaFileStore = new(SchemaVersion, jsonOptions, logger);
    }

    /// <inheritdoc />
    bool IRoomRulesAcceptanceStore.IsAccepted(Guid roomId, string rulesHash)
    {
        lock (syncRoot)
        {
            return Load().ContainsKey(BuildKey(roomId, rulesHash));
        }
    }

    /// <inheritdoc />
    void IRoomRulesAcceptanceStore.Accept(Guid roomId, string rulesHash)
    {
        lock (syncRoot)
        {
            var acceptances = Load();
            var roomPrefix = $"{roomId:N}:";

            foreach (var key in acceptances.Keys
                         .Where(x => x.StartsWith(roomPrefix, StringComparison.Ordinal))
                         .ToList())
            {
                acceptances.Remove(key);
            }

            acceptances[BuildKey(roomId, rulesHash)] = DateTime.UtcNow;
            schemaFileStore.Save(storePath, acceptances);
        }
    }

    private Dictionary<string, DateTime> Load()
        => schemaFileStore.LoadOrCreate(storePath, () => new Dictionary<string, DateTime>());

    private static string BuildKey(Guid roomId, string rulesHash)
        => $"{roomId:N}:{rulesHash}";
}
