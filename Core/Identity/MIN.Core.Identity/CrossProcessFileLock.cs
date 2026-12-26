namespace MIN.Core.Identity;

/// <summary>
/// Межпроцессная блокировка файла: named Mutex на Windows, файловая блокировка на Unix.
/// Named Mutex на Unix не поддерживается в .NET 8, поэтому там используется файл,
/// открытый с FileShare.None — блокировка снимается автоматически при завершении процесса.
/// </summary>
internal sealed class CrossProcessFileLock : IDisposable
{
    private const string MutexName = "Global\\MIN-Identity-File";
    private const int RetryDelayMilliseconds = 50;

    private readonly Mutex? mutex;
    private readonly string lockFilePath;
    private FileStream? heldFile;

    private CrossProcessFileLock(Mutex? mutex, string lockFilePath)
    {
        this.mutex = mutex;
        this.lockFilePath = lockFilePath;
    }

    /// <summary>
    /// Создать блокировку для текущей платформы
    /// </summary>
    /// <param name="lockFilePath">Путь к lock-файлу (используется только на Unix)</param>
    public static CrossProcessFileLock Create(string lockFilePath) =>
        OperatingSystem.IsWindows()
            ? new CrossProcessFileLock(new Mutex(false, MutexName), lockFilePath)
            : new CrossProcessFileLock(null, lockFilePath);

    /// <summary>
    /// Захватить блокировку; блокирует, пока её держит другой процесс
    /// </summary>
    public void Wait()
    {
        if (mutex is not null)
        {
            mutex.WaitOne();
            return;
        }

        while (true)
        {
            try
            {
                heldFile = new FileStream(
                    lockFilePath,
                    FileMode.OpenOrCreate,
                    FileAccess.ReadWrite,
                    FileShare.None);
                return;
            }
            catch (IOException)
            {
                Thread.Sleep(RetryDelayMilliseconds); // файл занят другим процессом — ждём
            }
        }
    }

    /// <summary>
    /// Освободить блокировку
    /// </summary>
    public void Release()
    {
        if (mutex is not null)
        {
            mutex.ReleaseMutex();
            return;
        }

        heldFile?.Dispose();
        heldFile = null;
    }

    /// <inheritdoc cref="IDisposable.Dispose"/>
    public void Dispose()
    {
        mutex?.Dispose();
        heldFile?.Dispose();
    }
}
