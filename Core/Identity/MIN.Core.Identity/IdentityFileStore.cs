using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MIN.Core.Entities.Contracts.Interfaces;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Identity.Contracts.Constants;
using MIN.Core.Identity.Contracts.Helpers;
using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Core.Identity.Contracts.Models;
using MIN.Helpers.Contracts.Helpers;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Helpers.Contracts.Models.Enums;

namespace MIN.Core.Identity;

/// <inheritdoc cref="IIdentityService"/>
public sealed class IdentityFileStore : IDisposable
{
    private readonly string identityPath;
    private readonly int appSlot;
    private readonly ILoggerProvider logger;
    private readonly IdentityAppInstanceResolver appInstanceResolver;
    private readonly SchemaFileStore schemaFileStore;
    private readonly SemaphoreSlim localKeyLock = new(1, 1);
    private readonly CrossProcessFileLock fileLock;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="IdentityService"/>
    /// </summary>
    public IdentityFileStore(IAppDataProvider appDataProvider, ILoggerProvider logger)
    {
        var identityDirectory = Path.Combine(appDataProvider.SharedDirectory, "identity");
        identityPath = Path.Combine(identityDirectory, "uuid.json");

        var jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        schemaFileStore = new SchemaFileStore(1, jsonOptions, logger);

        this.logger = logger;
        fileLock = CrossProcessFileLock.Create(Path.Combine(identityDirectory, "identity.lock"));
        appInstanceResolver = new IdentityAppInstanceResolver(Path.Combine(identityDirectory, "slots"));
        appSlot = appInstanceResolver.Slot;
    }

    /// <summary>
    /// Загрузить участника
    /// </summary>
    public ParticipantInfo? LoadParticipant()
    {
        localKeyLock.Wait();
        fileLock.Wait();

        try
        {
            if (!File.Exists(identityPath))
            {
                return null;
            }

            var entries = schemaFileStore.LoadOrCreate<List<IdentityEntry>>(identityPath, () => []);

            var foundEntry = entries.FirstOrDefault(x => x.Slot == appSlot);

            if (foundEntry == null)
            {
                return null;
            }

            if (VerifyHash(foundEntry.Id, foundEntry.Hash))
            {
                return new ParticipantInfo { Id = foundEntry.Id, Name = ParticipantNameSanitizer.Sanitize(foundEntry.Name) };
            }

            logger.Log($"Хеш участника в слоте {appSlot} не совпал — возможно ручное изменение. id пересоздан.", LogLevel.Warning);
            return null;

        }
        finally
        {
            localKeyLock.Release();
            fileLock.Release();
        }
    }

    /// <summary>
    /// Сохранить данные участника
    /// </summary>
    public void SaveParticipant(IParticipantData participant)
    {
        localKeyLock.Wait();
        fileLock.Wait();
        try
        {
            var entries = schemaFileStore.LoadOrCreate<List<IdentityEntry>>(identityPath, () => []);

            var entry = entries.FirstOrDefault(x => x.Slot == appSlot);

            var wasNull = false;

            if (entry == null)
            {
                wasNull = true;
                entry = new IdentityEntry()
                {
                    Slot = appSlot,
                };
            }

            entry.Id = participant.Id;
            entry.Name = ParticipantNameSanitizer.Sanitize(participant.Name);
            entry.Hash = ComputeHash(entry.Id);

            if (wasNull)
            {
                entries.Add(entry);
            }

            schemaFileStore.Save(identityPath, entries);
        }
        finally
        {
            localKeyLock.Release();
            fileLock.Release();
        }
    }

    /// <summary>
    /// Сохранить данные участника асинхронно
    /// </summary>
    public Task SaveParticipantAsync(IParticipantData participant)
        // Mutex имеет thread affinity: после await продолжение может уйти на другой поток,
        // и ReleaseMutex бросит ApplicationException. Выполняем синхронную версию целиком на одном потоке.
        => Task.Run(() => SaveParticipant(participant));

    private static string ComputeHash(Guid id)
        => Convert.ToBase64String(HMACSHA256.HashData(IdentityConstants.HashSecret, id.ToByteArray()));

    private static bool VerifyHash(Guid id, string stored)
    {
        var expected = ComputeHash(id);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(stored), Encoding.UTF8.GetBytes(expected));
    }


    /// <inheritdoc cref="IDisposable.Dispose"/>
    public void Dispose()
    {
        fileLock.Dispose();
        appInstanceResolver.Dispose();
    }
}
