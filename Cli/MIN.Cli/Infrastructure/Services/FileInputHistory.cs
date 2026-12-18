using MIN.Cli.Contracts.Interfaces;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Helpers.Contracts.Models.Enums;

namespace MIN.Cli.Infrastructure.Services;

/// <summary>
/// История ввода REPL в файле <c>cli/input-history.txt</c> общей папки приложения
/// </summary>
public class FileInputHistory : IInputHistory
{
    private const int MaxEntries = 500;
    private readonly object gate = new();
    private readonly List<string> entries = [];
    private readonly string filePath;
    private readonly ILoggerProvider logger;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="FileInputHistory"/>
    /// </summary>
    public FileInputHistory(IAppDataProvider appDataProvider, ILoggerProvider logger)
    {
        this.logger = logger;
        filePath = Path.Combine(appDataProvider.SharedDirectory, "cli", "input-history.txt");
        Load();
    }

    /// <inheritdoc cref="IInputHistory.Entries" />
    public IReadOnlyList<string> Entries
    {
        get
        {
            lock (gate)
            {
                return [.. entries];
            }
        }
    }

    /// <inheritdoc cref="IInputHistory.Add" />
    public void Add(string line)
    {
        lock (gate)
        {
            if (string.IsNullOrWhiteSpace(line)
                || (entries.Count > 0 && entries[^1] == line)
                || IsSensitive(line))
            {
                return;
            }

            entries.Add(line);

            if (entries.Count > MaxEntries)
            {
                entries.RemoveRange(0, entries.Count - MaxEntries);
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
                File.AppendAllText(filePath, line + Environment.NewLine);
            }
            catch (Exception ex)
            {
                logger.Log($"Не удалось сохранить историю ввода: {ex.Message}", LogLevel.Warning);
            }
        }
    }

    /// <summary>
    /// Строки с паролями не попадают в историю
    /// </summary>
    static internal bool IsSensitive(string line) =>
        line.Contains("--password", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("set password", StringComparison.OrdinalIgnoreCase);

    private void Load()
    {
        try
        {
            if (!File.Exists(filePath))
            {
                return;
            }

            var lines = File.ReadAllLines(filePath)
                .Where(l => !string.IsNullOrWhiteSpace(l) && !IsSensitive(l));

            lock (gate)
            {
                entries.AddRange(lines);

                if (entries.Count > MaxEntries)
                {
                    entries.RemoveRange(0, entries.Count - MaxEntries);
                }
            }
        }
        catch (Exception ex)
        {
            logger.Log($"Не удалось загрузить историю ввода: {ex.Message}", LogLevel.Warning);
        }
    }
}
