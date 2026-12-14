using FluentAssertions;
using MIN.Cli.Contracts.Attributes;
using MIN.Cli.Contracts.Exceptions;
using MIN.Cli.Infrastructure.Services;
using Xunit;

namespace MIN.Cli.Tests.ServiceTests;

/// <summary>
/// Тесты <see cref="CliArgsBinder"/>
/// </summary>
public class CliArgsBinderTests
{
    private sealed class SampleArgs
    {
        /// <summary>
        /// Цель
        /// </summary>
        [CliPositional(0, Required = true, Description = "цель")]
        public string Target { get; init; } = null!;

        /// <summary>
        /// Количество
        /// </summary>
        [CliOption("count", Meta = "N", Description = "количество")]
        public int? Count { get; init; }

        /// <summary>
        /// Флаг
        /// </summary>
        [CliOption("force", Description = "флаг")]
        public bool Force { get; init; }

        /// <summary>
        /// Заголовок
        /// </summary>
        [CliOption("title", Meta = "текст", Description = "заголовок")]
        public string? Title { get; init; }
    }

    /// <summary>
    /// Привязка должна заполнять позиционные и именованные аргументы
    /// </summary>
    [Fact]
    public void BindShouldMapPositionalAndOptions()
    {
        var args = CliArgsBinder.Bind<SampleArgs>(["Bob", "--count", "3", "--force", "--title", "a b"]);

        args.Target.Should().Be("Bob");
        args.Count.Should().Be(3);
        args.Force.Should().BeTrue();
        args.Title.Should().Be("a b");
    }

    /// <summary>
    /// Привязка должна поддерживать форму --имя=значение
    /// </summary>
    [Fact]
    public void BindShouldParseInlineValue()
    {
        var args = CliArgsBinder.Bind<SampleArgs>(["Bob", "--count=5"]);

        args.Count.Should().Be(5);
    }

    /// <summary>
    /// Привязка должна бросать исключение для неизвестного параметра
    /// </summary>
    [Fact]
    public void BindShouldThrowOnUnknownOption()
    {
        var act = () => CliArgsBinder.Bind<SampleArgs>(["Bob", "--wat", "1"]);

        act.Should().Throw<CliArgsException>().WithMessage("*Неизвестный параметр*");
    }

    /// <summary>
    /// Привязка должна бросать исключение при отсутствии обязательного позиционного
    /// </summary>
    [Fact]
    public void BindShouldThrowOnMissingRequiredPositional()
    {
        var act = () => CliArgsBinder.Bind<SampleArgs>(["--force"]);

        act.Should().Throw<CliArgsException>().WithMessage("*обязательный аргумент*");
    }

    /// <summary>
    /// Привязка должна бросать исключение для лишнего позиционного
    /// </summary>
    [Fact]
    public void BindShouldThrowOnExtraPositional()
    {
        var act = () => CliArgsBinder.Bind<SampleArgs>(["Bob", "Alice"]);

        act.Should().Throw<CliArgsException>().WithMessage("*Лишний аргумент*");
    }

    /// <summary>
    /// Привязка должна бросать исключение при неверном числе
    /// </summary>
    [Fact]
    public void BindShouldThrowOnInvalidIntValue()
    {
        var act = () => CliArgsBinder.Bind<SampleArgs>(["Bob", "--count", "abc"]);

        act.Should().Throw<CliArgsException>().WithMessage("*Неверное значение*");
    }

    /// <summary>
    /// Usage должен отображать обязательные без скобок и bool без значения
    /// </summary>
    [Fact]
    public void BuildUsageShouldRenderPositionalOptionsAndFlags()
    {
        var usage = CliArgsBinder.BuildUsage(typeof(SampleArgs));

        usage.Should().Be("<аргумент> [--count <N>] [--force] [--title <текст>]");
    }
}
