namespace MIN.Core.Identity;

/// <summary>
/// Резолвер количества запущенных экземпляров приложения на этом ПК
/// </summary>
public sealed class IdentityAppInstanceResolver : IDisposable
{
    private const string MutexPrefix = "Global\\MIN-Identity-Slot-";
    private const string SlotFileName = "slot-{0}.lock";

    /// <summary>
    /// Количество слотов экземпляров приложения
    /// </summary>
    public const int MaxSlots = 64;

    private readonly Func<bool> isWindows;
    private readonly string? lockDirectory;
    private Mutex? ownedMutex;
    private FileStream? ownedSlotFile;

    /// <summary>
    /// Слот приложения
    /// </summary>
    public int Slot { get; private set; } = MaxSlots;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="IdentityAppInstanceResolver"/>
    /// </summary>
    /// <param name="lockDirectory">Каталог файловых блокировок слотов на Unix; null — слот не занимает</param>
    public IdentityAppInstanceResolver(string? lockDirectory = null)
        : this(OperatingSystem.IsWindows, lockDirectory)
    {
    }

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="IdentityAppInstanceResolver"/>
    /// </summary>
    /// <param name="isWindows">Предикат платформы (для тестов)</param>
    /// <param name="lockDirectory">Каталог файловых блокировок слотов на Unix; null — слот не занимает</param>
    public IdentityAppInstanceResolver(Func<bool> isWindows, string? lockDirectory = null)
    {
        this.isWindows = isWindows;
        this.lockDirectory = lockDirectory;

        if (isWindows())
        {
            AcquireByNamedMutex();
        }
        else
        {
            AcquireByLockFile();
        }
    }

    /// <inheritdoc cref="IDisposable.Dispose"/>
    public void Dispose()
    {
        ownedMutex?.Close();
        ownedSlotFile?.Dispose();
    }

    private void AcquireByNamedMutex()
    {
        for (var slot = 0; slot < MaxSlots; slot++)
        {
            var mutex = new Mutex(initiallyOwned: false, MutexPrefix + slot);
            bool owned;
            try
            {
                owned = mutex.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                owned = true; // прежний владелец упал — слот наш
            }
            catch (UnauthorizedAccessException)
            {
                mutex.Close();
                continue;
            }

            if (owned)
            {
                ownedMutex = mutex;
                Slot = slot;
                return;
            }

            mutex.Close();
        }

        // Все слоты заняты: id не будет уникально персистентным (крайний случай).
    }

    private void AcquireByLockFile()
    {
        if (lockDirectory is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(lockDirectory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        for (var slot = 0; slot < MaxSlots; slot++)
        {
            try
            {
                ownedSlotFile = new FileStream(
                    Path.Combine(lockDirectory, string.Format(SlotFileName, slot)),
                    FileMode.OpenOrCreate,
                    FileAccess.ReadWrite,
                    FileShare.None);
            }
            catch (IOException)
            {
                continue; // слот занят другим процессом
            }

            Slot = slot;
            return;
        }

        // Все слоты заняты: id не будет уникально персистентным (крайний случай).
    }
}
