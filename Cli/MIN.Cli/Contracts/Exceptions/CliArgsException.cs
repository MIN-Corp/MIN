namespace MIN.Cli.Contracts.Exceptions;

/// <summary>
/// Ошибка разбора аргументов команды
/// </summary>
public class CliArgsException : Exception
{
    /// <summary>
    /// Создать ошибку разбора аргументов
    /// </summary>
    public CliArgsException(string message) : base(message)
    {
    }
}
