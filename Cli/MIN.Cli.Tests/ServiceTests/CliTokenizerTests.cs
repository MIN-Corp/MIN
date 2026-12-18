using FluentAssertions;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Infrastructure.Services;
using Xunit;

namespace MIN.Cli.Tests.ServiceTests;

/// <summary>
/// Тесты <see cref="CliTokenizer"/>
/// </summary>
public class CliTokenizerTests
{
    /// <summary>
    /// Токенизация должна разбивать по пробелам
    /// </summary>
    [Fact]
    public void TokenizeShouldSplitByWhitespace()
    {
        var tokens = CliTokenizer.Tokenize("host --name MyRoom --port 5550");

        tokens.Should().BeEquivalentTo((IReadOnlyList<string>)["host", "--name", "MyRoom", "--port", "5550"]);
    }

    /// <summary>
    /// Токенизация должна склеивать кавычки в один токен
    /// </summary>
    [Fact]
    public void TokenizeShouldKeepQuotedValueAsSingleToken()
    {
        var tokens = CliTokenizer.Tokenize("kick \"Bob Marley\" --reason \"спам и флуд\"");

        tokens.Should().BeEquivalentTo((IReadOnlyList<string>)["kick", "Bob Marley", "--reason", "спам и флуд"]);
    }

    /// <summary>
    /// Токенизация должна игнорировать лишние пробелы
    /// </summary>
    [Fact]
    public void TokenizeShouldIgnoreExtraWhitespace()
    {
        var tokens = CliTokenizer.Tokenize("   host   ");

        tokens.Should().ContainSingle().Which.Should().Be("host");
    }

    /// <summary>
    /// Токенизация должна бросать исключение при незакрытой кавычке
    /// </summary>
    [Fact]
    public void TokenizeShouldThrowOnUnclosedQuote()
    {
        var act = () => CliTokenizer.Tokenize("kick \"Bob");

        act.Should().Throw<CliArgsException>();
    }
}
