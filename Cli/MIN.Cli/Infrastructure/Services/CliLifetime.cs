using MIN.Cli.Contracts.Interfaces;

namespace MIN.Cli.Infrastructure.Services;

/// <summary>
/// Хранит источник отмены цикла REPL и управляет завершением хоста
/// </summary>
public class CliLifetime : ICliLifetime, IDisposable
{
    private readonly CancellationTokenSource replCts = new();
    private bool disposed;

    /// <inheritdoc cref="ICliLifetime.ReplToken" />
    public CancellationToken ReplToken
    {
        get
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            return replCts.Token;
        }
    }

    /// <inheritdoc cref="ICliLifetime.RequestExit" />
    public void RequestExit() => replCts.Cancel();

    /// <inheritdoc cref="IDisposable.Dispose" />
    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        replCts.Dispose();
    }
}
