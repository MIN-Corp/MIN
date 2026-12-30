using MIN.Helpers.Contracts.Interfaces;

namespace MIN.Helpers.Services;

/// <inheritdoc cref="IVersionProvider"/>
public class VersionProvider : IVersionProvider
{
    /// <inheritdoc />
    public Version Version { get; init; }

    bool IVersionProvider.IsVersionCompatible(Version version)
        => Version.Major == version.Major && Version.Minor == version.Minor && Version.Build == version.Build;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="VersionProvider"/>
    /// </summary>
    public VersionProvider(Version version)
    {
        Version = version;
    }
}
