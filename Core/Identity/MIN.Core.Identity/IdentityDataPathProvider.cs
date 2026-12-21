using MIN.Core.Identity.Contracts.Interfaces;
using MIN.Helpers.Contracts.Interfaces;

namespace MIN.Core.Identity;

/// <inheritdoc cref="IIdentityDataPathProvider"/>
public sealed class IdentityDataPathProvider : IIdentityDataPathProvider
{
    /// <inheritdoc />
    public string RoomsDirectory { get; }

    /// <inheritdoc />
    public string FilesDirectory { get; }

    /// <inheritdoc />
    public string CryptographyDirectory { get; }

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="IdentityDataPathProvider"/>
    /// </summary>
    public IdentityDataPathProvider(IAppDataProvider appDataProvider, IIdentityService identityService)
    {
        var identityPath1 = Path.Combine(appDataProvider.SharedDirectory, "identities", $"{identityService.SelfParticipant.Id}");
        RoomsDirectory = Path.Combine(identityPath1, "rooms");
        CryptographyDirectory = Path.Combine(identityPath1, "cryptography");
        FilesDirectory = Path.Combine(identityPath1, "files");
    }
}
