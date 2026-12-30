using Velopack.Sources;

namespace MIN.Helpers.Updates.Velopack.Services;

/// <summary>
/// Загрузчик файлов обновлений с коротким таймаутом для запросов метаданных
/// </summary>
public class UpdateFileDownloader : HttpClientFileDownloader
{
    private const double MetadataTimeoutMinutes = 0.25;

    /// <inheritdoc />
    public override Task<byte[]> DownloadBytes(string url, IDictionary<string, string>? headers, double timeout)
        => base.DownloadBytes(url, headers, Math.Min(timeout, MetadataTimeoutMinutes));

    /// <inheritdoc />
    public override Task<string> DownloadString(string url, IDictionary<string, string>? headers, double timeout)
        => base.DownloadString(url, headers, Math.Min(timeout, MetadataTimeoutMinutes));
}
