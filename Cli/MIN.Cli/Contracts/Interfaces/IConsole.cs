namespace MIN.Cli.Contracts.Interfaces;

/// <summary>
/// Консоль для ввода/вывода информации
/// </summary>
public interface IConsole
{
    /// <summary>
    /// Вывести текст без перевода строки
    /// </summary>
    void Write(string value);

    /// <summary>
    /// Вывести строку текста
    /// </summary>
    void WriteLine(string value);

    /// <summary>
    /// Прочитать строку из ввода; null при закрытии потока ввода
    /// </summary>
    string? ReadLine();
}
