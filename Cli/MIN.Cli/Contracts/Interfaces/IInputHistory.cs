namespace MIN.Cli.Contracts.Interfaces;

/// <summary>
/// Постоянная история ввода REPL
/// </summary>
public interface IInputHistory
{
    /// <summary>
    /// Загруженные записи истории (в порядке добавления)
    /// </summary>
    IReadOnlyList<string> Entries { get; }

    /// <summary>
    /// Добавить введённую строку и сохранить её в файл
    /// </summary>
    void Add(string line);
}
