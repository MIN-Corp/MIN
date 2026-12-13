using System.Text;
using MIN.Cli.Contracts.Exceptions;

namespace MIN.Cli.Infrastructure.Services;

/// <summary>
/// Разбивает строку ввода на токены, поддерживая кавычки ("Bob Marley")
/// </summary>
public static class CliTokenizer
{
    /// <summary>
    /// Разбить строку на токены
    /// </summary>
    public static IReadOnlyList<string> Tokenize(string line)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;
        var hasToken = false;

        foreach (var c in line)
        {
            if (c == '"')
            {
                inQuotes = !inQuotes;
                hasToken = true;
            }
            else if (!inQuotes && char.IsWhiteSpace(c))
            {
                if (!hasToken)
                {
                    continue;
                }

                tokens.Add(current.ToString());
                current.Clear();
                hasToken = false;
            }
            else
            {
                current.Append(c);
                hasToken = true;
            }
        }

        if (hasToken)
        {
            tokens.Add(current.ToString());
        }

        if (inQuotes)
        {
            throw new CliArgsException("Незакрытая кавычка в команде");
        }

        return tokens;
    }
}
